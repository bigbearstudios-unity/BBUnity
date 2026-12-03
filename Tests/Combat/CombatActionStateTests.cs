using System.Collections.Generic;
using BBUnity.Entities;
using BBUnity.Identity;
using BBUnity.Magnitudes;
using BBUnity.Statistics;
using BBUnity.Statistics.Tests;
using BBUnity.Tags;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Combat.Tests {

    /// <summary>Known actions, cooldowns on entity time, the cases of <c>CanUse</c>, spending, and the hit an action creates.</summary>
    public class CombatActionStateTests : StatisticTestBase {

        private static readonly UniqueId Sword = UniqueId.FromKey("test.sword");

        private TestGame _game;
        private ResourceStatisticDefinition _health;
        private ResourceStatisticDefinition _mana;
        private EntityModel _hero;

        [SetUp]
        public void SetUp() {
            _game = TestGame.Create();
            _health = Resource("Health", 100f);
            _mana = Resource("Mana", 50f);
            _hero = Model(_game, _health, _mana);
        }

        [TearDown]
        public void TearDown() {
            _game.Dispose();
        }

        private CombatActionDefinition Action(string name, params ActionTrait[] traits) {
            var action = Made(ScriptableObject.CreateInstance<CombatActionDefinition>());
            action.name = name;
            Set(action, "_uniqueId", UniqueId.FromKey("test.action." + name));
            foreach (var trait in traits) action.AddTrait(trait);
            return action;
        }

        private CombatActionDefinition Known(string name, params ActionTrait[] traits) {
            var action = Action(name, traits);
            _hero.Actions.AddKnownAction(action, Sword);
            return action;
        }

        private static DamageEntry Damage(ResourceStatisticDefinition target, float amount) {
            var magnitude = new FixedMagnitude();
            Set(magnitude, "_amount", amount);
            var entry = new DamageEntry();
            Set(entry, "_target", target);
            Set(entry, "_damageValue", magnitude);
            return entry;
        }

        // ---- known actions ----

        [Test]
        public void An_action_the_entity_has_not_learned_cannot_be_used() {
            var slash = Action("Slash");

            Assert.That(_hero.Actions.Check(slash), Is.EqualTo(ActionUse.NotKnown));
            Assert.That(_hero.Actions.TryUse(slash), Is.False);
        }

        [Test]
        public void Taking_back_a_source_forgets_only_what_it_taught() {
            var slash = Known("Slash");
            var fireball = Action("Fireball");
            _hero.Actions.AddKnownAction(fireball, UniqueId.FromKey("test.tome"));
            _hero.Actions.AddKnownAction(slash, UniqueId.FromKey("test.tome"));

            _hero.Actions.RemoveAll(UniqueId.FromKey("test.tome"));

            Assert.That(_hero.Actions.Knows(fireball), Is.False);
            Assert.That(_hero.Actions.Knows(slash), Is.True, "the sword also taught it");
            Assert.That(_hero.Actions.KnownActions, Has.Count.EqualTo(1));
        }

        // ---- cooldowns ----

        [Test]
        public void A_used_action_is_not_ready_until_its_cooldown_has_passed() {
            var slash = Known("Slash", new Cooldown(1000));

            Assert.That(_hero.Actions.TryUse(slash), Is.True);
            Assert.That(_hero.Actions.Check(slash), Is.EqualTo(ActionUse.OnCooldown));

            _game.Advance(0.5f);
            Assert.That(_hero.Actions.IsReady(slash), Is.False);
            Assert.That(_hero.Actions.Remaining(slash), Is.EqualTo(0.5f).Within(0.05f));

            _game.Advance(0.6f);
            Assert.That(_hero.Actions.IsReady(slash), Is.True);
            Assert.That(_hero.Actions.TryUse(slash), Is.True);
        }

        [Test]
        public void An_action_with_no_cooldown_can_be_used_again_at_once() {
            var poke = Known("Poke");

            Assert.That(_hero.Actions.TryUse(poke), Is.True);
            Assert.That(_hero.Actions.TryUse(poke), Is.True);
        }

        [Test]
        public void The_cooldown_follows_the_entitys_own_time() {
            var slash = Known("Slash", new Cooldown(1000));
            _hero.Actions.TryUse(slash);

            _hero.TimeScales.Push(UniqueId.FromKey("test.slow"), 0.5f);
            _game.Advance(1.2f);
            Assert.That(_hero.Actions.IsReady(slash), Is.False, "half speed: 0.6s of 1s has passed");

            _hero.TimeScales.Push(UniqueId.FromKey("test.stop"), 0f);
            _game.Advance(5f);
            Assert.That(_hero.Actions.IsReady(slash), Is.False, "a stopped entity's cooldown holds");
        }

        // ---- CanUse ----

        [Test]
        public void An_action_it_cannot_afford_is_not_used_and_costs_nothing() {
            var fireball = Known("Fireball", new Costs(new ResourceCost(_mana, 60f)));

            Assert.That(_hero.Actions.Check(fireball), Is.EqualTo(ActionUse.CannotAfford));
            Assert.That(_hero.Actions.TryUse(fireball), Is.False);
            Assert.That(_hero.Statistics.TryGet(_mana, out var mana) && mana.Current == 50f, Is.True);
        }

        [Test]
        public void Using_an_action_spends_every_cost() {
            var fireball = Known("Fireball", new Costs(new ResourceCost(_mana, 20f), new ResourceCost(_health, 5f)));

            Assert.That(_hero.Actions.TryUse(fireball), Is.True);

            Assert.That(_hero.Statistics.Get(_mana).Current, Is.EqualTo(30f));
            Assert.That(_hero.Statistics.Get(_health).Current, Is.EqualTo(95f));
        }

        [Test]
        public void A_target_beyond_the_reach_is_out_of_range_and_no_target_skips_the_check() {
            var claw = Known("Claw", new Reach(1.5f));

            Assert.That(_hero.Actions.Check(claw, 1.0f), Is.EqualTo(ActionUse.Ready));
            Assert.That(_hero.Actions.Check(claw, 1.5f), Is.EqualTo(ActionUse.Ready));
            Assert.That(_hero.Actions.Check(claw, 2.0f), Is.EqualTo(ActionUse.OutOfRange));
            Assert.That(_hero.Actions.Check(claw), Is.EqualTo(ActionUse.Ready));
        }

        [Test]
        public void An_action_with_no_reach_has_no_range_limit() {
            var shout = Known("Shout");

            Assert.That(_hero.Actions.Check(shout, 9999f), Is.EqualTo(ActionUse.Ready));
        }

        [Test]
        public void A_requirement_blocks_the_action_until_the_tags_are_held() {
            var armed = Tag("Armed");
            var stunned = Tag("Stunned");
            var smite = Known("Smite", new Requirements(new TagQuery(TagSet.Of(armed), default, TagSet.Of(stunned))));

            Assert.That(_hero.Actions.Check(smite), Is.EqualTo(ActionUse.RequirementsNotMet));

            _hero.Tags.Add(armed, Sword);
            Assert.That(_hero.Actions.Check(smite), Is.EqualTo(ActionUse.Ready));

            _hero.Tags.Add(stunned, Sword);
            Assert.That(_hero.Actions.Check(smite), Is.EqualTo(ActionUse.RequirementsNotMet));
        }

        [Test]
        public void The_reason_is_the_first_that_fails_in_a_fixed_order() {
            var fireball = Known("Fireball", new Cooldown(1000), new Costs(new ResourceCost(_mana, 20f)));
            _hero.Actions.TryUse(fireball);
            _hero.Statistics.Get(_mana).Set(0f);

            Assert.That(_hero.Actions.Check(fireball), Is.EqualTo(ActionUse.OnCooldown));
        }

        // ---- events ----

        [Test]
        public void Using_an_action_publishes_it_once() {
            var seen = new List<ActionUsed>();
            _game.Root.Events.Subscribe<ActionUsed>(_game.Session.Lifetime, used => seen.Add(used));
            var slash = Known("Slash");

            _hero.Actions.TryUse(slash);
            _hero.Actions.TryUse(Action("Unknown"));

            Assert.That(seen, Has.Count.EqualTo(1));
            Assert.That(seen[0].Entity, Is.EqualTo(_hero.Id));
            Assert.That(seen[0].Action, Is.EqualTo(slash.Id));
        }

        // ---- the hit ----

        [Test]
        public void The_hit_carries_the_damage_tags_attacker_and_action() {
            var fire = Tag("Fire");
            var fireball = Known("Fireball", new DealsDamage(Damage(_health, 15f), Damage(_mana, 4f)), new CarriesTags(TagSet.Of(fire)));

            var hit = _hero.Actions.CreateHit(fireball);

            Assert.That(hit.Damages, Has.Count.EqualTo(2));
            Assert.That(hit.Damages[0].Statistic, Is.SameAs(_health));
            Assert.That(hit.Damages[0].Amount, Is.EqualTo(15f));
            Assert.That(hit.HasTag(fire), Is.True);
            Assert.That(hit.Attacker.Id, Is.EqualTo(_hero.Id));
            Assert.That(hit.Action, Is.SameAs(fireball));
        }

        [Test]
        public void A_hit_from_an_action_goes_through_the_targets_damage_pipeline() {
            var target = Model(_game, _health);
            var slash = Known("Slash", new DealsDamage(Damage(_health, 10f)));

            target.Damage.Receive(_hero.Actions.CreateHit(slash));

            Assert.That(target.Statistics.Get(_health).Current, Is.EqualTo(90f));
        }
    }
}
