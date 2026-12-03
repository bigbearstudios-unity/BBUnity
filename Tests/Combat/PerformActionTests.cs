using System.Collections.Generic;
using BBUnity.Combat.Delivery;
using BBUnity.Conditions;
using BBUnity.Entities;
using BBUnity.Entities.Building;
using BBUnity.Identity;
using BBUnity.Items;
using BBUnity.Localization;
using BBUnity.Magnitudes;
using BBUnity.Statistics;
using BBUnity.Statistics.Tests;
using BBUnity.StatusEffects;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Combat.Tests {

    /// <summary>
    /// <see cref="PerformAction"/> (an outcome that runs a combat action through the performer's controller), <see cref="OutcomePart"/> (a status effect
    /// that runs outcomes when applied, on a tick and when it ends) and the <see cref="Usable"/> item trait that holds an outcome list.
    /// </summary>
    public class PerformActionTests : StatisticTestBase {

        private sealed class TestEntity : Entity { }

        private sealed class Record : Outcome {
            public readonly List<(EntityModel Self, EntityModel Target)> Calls = new List<(EntityModel, EntityModel)>();
            public override void Execute(OutcomeContext context) { Calls.Add((context.Self, context.Target)); }
        }

        private TestGame _game;
        private ResourceStatisticDefinition _health;
        private EntityDefinition _definition;
        private readonly List<GameObject> _objects = new List<GameObject>();

        [SetUp]
        public void SetUp() {
            _game = TestGame.Create();
            _health = Resource("Health", 100f);
            _definition = Entity(new[] { new StatisticEntry(_health) });
            _game.Session.Register(new CombatRelations());
        }

        [TearDown]
        public void TearDown() {
            foreach (var made in _objects) { if (made != null) Object.DestroyImmediate(made); }
            _objects.Clear();
            _game.Dispose();
        }

        private EntityModel Combatant() { return Build(_game, _definition); }

        private CombatActionDefinition Action(string name, float damage, params ActionTrait[] more) {
            var action = Made(ScriptableObject.CreateInstance<CombatActionDefinition>());
            action.name = name;
            Set(action, "_uniqueId", UniqueId.FromKey("test.action." + name));
            if (damage > 0f) {
                var magnitude = new FixedMagnitude();
                Set(magnitude, "_amount", damage);
                var entry = new DamageEntry();
                Set(entry, "_target", _health);
                Set(entry, "_damageValue", magnitude);
                action.AddTrait(new DealsDamage(entry));
            }
            foreach (var trait in more) action.AddTrait(trait);
            return action;
        }

        private float HealthOf(EntityModel model) { return model.Statistics.Get(_health).Current; }

        private static OutcomeContext Context(EntityModel self, EntityModel target) {
            return new OutcomeContext { Self = self, Target = target, Source = UniqueId.FromKey("test.source") };
        }

        // ---- the outcome ----

        [Test]
        public void The_method_animation_events_call_has_no_overload() {
            // Unity refuses to call an overloaded method from an animation event.
            var named = System.Array.FindAll(typeof(CombatActionController).GetMethods(), m => m.Name == "PerformAction");
            Assert.That(named.Length, Is.EqualTo(1));
            Assert.That(named[0].GetParameters().Length, Is.EqualTo(1));
            Assert.That(named[0].GetParameters()[0].ParameterType, Is.EqualTo(typeof(string)));
        }

        [Test]
        public void An_outcome_list_triggers_a_combat_action_and_its_damage_lands_on_the_other_party() {
            var user = Combatant();
            var target = Combatant();
            var bolt = Action("Bolt", 30f);
            var usable = new Usable(true, new PerformAction(bolt, PerformAction.Performer.Self));

            Usable.Use(usable, user, target, UniqueId.FromKey("test.item.scroll"));

            Assert.That(HealthOf(target), Is.EqualTo(70f));
            Assert.That(HealthOf(user), Is.EqualTo(100f));
        }

        [Test]
        public void By_default_the_target_performs_the_action_and_an_action_with_no_damage_runs_its_outcomes() {
            var user = Combatant();
            var drinker = SceneEntity("Drinker", null).GetComponent<Entity>().Model;
            var record = new Record();
            var potion = Action("Potion", 0f, new OnHitOutcomes(record));

            new PerformAction(potion).Execute(Context(user, drinker));
            _game.Advance(0.1f);

            Assert.That(record.Calls.Count, Is.EqualTo(1), "the action's outcomes ran once");
            Assert.That(record.Calls[0].Target, Is.EqualTo(drinker), "on the one who drank it");
            Assert.That(HealthOf(drinker), Is.EqualTo(100f));
        }

        [Test]
        public void Costs_and_the_cooldown_apply_as_for_any_use() {
            var user = Combatant();
            var other = Combatant();
            var action = Action("Slow", 10f, new Cooldown(1000));
            var outcome = new PerformAction(action, PerformAction.Performer.Self);

            Assert.That(outcome.Use(user, other), Is.True);
            Assert.That(outcome.Use(user, other), Is.False, "still cooling down");
            Assert.That(HealthOf(other), Is.EqualTo(90f));

            _game.Advance(1.1f);
            Assert.That(outcome.Use(user, other), Is.True);
            Assert.That(HealthOf(other), Is.EqualTo(80f));
        }

        [Test]
        public void Describe_reports_the_damage_the_action_would_do_through_the_preview_and_changes_nothing() {
            var user = Combatant();
            var target = Combatant();
            var outcome = new PerformAction(Action("Strike", 30f), PerformAction.Performer.Self);

            var arguments = outcome.Describe(Context(user, target));

            TextArgument damage, name;
            Assert.That(arguments.TryGet("damage", out damage), Is.True);
            Assert.That(damage.Number, Is.EqualTo(30d));
            Assert.That(arguments.TryGet("action", out name), Is.True);
            Assert.That(name.Text, Is.EqualTo("Strike"));
            Assert.That(HealthOf(target), Is.EqualTo(100f));
        }

        [Test]
        public void An_entity_with_a_scene_object_performs_through_its_controller_and_a_delivery_starts() {
            var action = Action("Smite", 25f, new Delivers(new DirectDelivery(DirectTarget.Selected)));
            var performer = SceneEntity("Performer", action);
            var victim = Combatant();

            var used = new PerformAction(action, PerformAction.Performer.Self).Use(performer.GetComponent<Entity>().Model, victim);

            Assert.That(used, Is.True);
            Assert.That(HealthOf(victim), Is.EqualTo(75f), "the direct delivery hit the entity it was aimed at");
        }

        // An entity with a scene object: its controller performs actions and its damage controller runs a hit's outcomes.
        private GameObject SceneEntity(string name, CombatActionDefinition action) {
            var go = new GameObject(name);
            _objects.Add(go);
            go.SetActive(false);
            go.AddComponent<TestEntity>().SourceDefinition = _definition;
            go.AddComponent<DamageController>();
            var controller = go.AddComponent<CombatActionController>();
            if (action != null) controller.AddKnownAction(action);
            go.SetActive(true);
            return go;
        }

        // ---- the status effect part ----

        private StatusEffectDefinition Effect(string name, StatusEffectSettings settings, params StatusEffectPart[] parts) {
            var definition = Made(ScriptableObject.CreateInstance<StatusEffectDefinition>());
            definition.name = name;
            Set(definition, "_uniqueId", UniqueId.FromKey("test.effect." + name));
            definition.SetSettings(settings);
            foreach (var part in parts) definition.AddPart(part);
            return definition;
        }

        [Test]
        public void An_outcome_part_runs_when_applied_on_each_tick_and_when_the_effect_ends() {
            var caster = Combatant();
            var victim = Combatant();
            var applied = new Record();
            var tick = new Record();
            var ended = new Record();
            var effect = Effect("Fuse", new StatusEffectSettings().WithDuration(3f),
                new OutcomePart(OutcomeWhen.Applied, applied), new OutcomePart(1f, tick), new OutcomePart(OutcomeWhen.Removed, ended));

            victim.StatusEffects.Apply(effect, caster.Id);
            _game.Advance(0.1f);
            Assert.That(applied.Calls.Count, Is.EqualTo(1));
            Assert.That(applied.Calls[0].Self, Is.EqualTo(caster), "the applier acts");
            Assert.That(applied.Calls[0].Target, Is.EqualTo(victim), "on the entity that has the effect");

            _game.Advance(2.5f);
            Assert.That(tick.Calls.Count, Is.EqualTo(2), "at one and two seconds");
            Assert.That(ended.Calls.Count, Is.EqualTo(0));

            _game.Advance(1f);
            Assert.That(ended.Calls.Count, Is.EqualTo(1), "when it ran out");
        }

        [Test]
        public void An_effect_can_run_a_combat_action_when_it_ends() {
            var caster = Combatant();
            var victim = Combatant();
            var neighbour = Combatant();
            var blast = Action("Blast", 40f);
            var effect = Effect("Bomb", new StatusEffectSettings().WithDuration(1f), new OutcomePart(OutcomeWhen.Removed, new PerformAction(blast, PerformAction.Performer.Self)));

            victim.StatusEffects.Apply(effect, caster.Id);
            _game.Advance(1.5f);

            Assert.That(HealthOf(caster), Is.EqualTo(100f));
            Assert.That(HealthOf(victim), Is.EqualTo(60f), "the entity that carried the bomb is the one the action was done to");
        }

        [Test]
        public void An_outcome_part_with_nothing_to_run_is_reported_by_validation() {
            var issues = new List<BBUnity.Support.Validation.ValidationIssue>();
            var effect = Effect("Empty", new StatusEffectSettings(), new OutcomePart(OutcomeWhen.None));
            effect.Validate(issues);

            Assert.That(issues.Exists(i => i.Message.Contains("runs nothing")), Is.True);
        }
    }
}
