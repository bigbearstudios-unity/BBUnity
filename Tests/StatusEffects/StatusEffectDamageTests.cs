using System.Linq;
using BBUnity.Combat;
using BBUnity.Entities;
using BBUnity.Identity;
using BBUnity.Statistics;
using BBUnity.Statistics.Tests;
using BBUnity.Tags;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.StatusEffects.Tests {

    /// <summary>A status effect's damage goes through the entity's damage pipeline, and an interceptor part takes hits while the effect lasts.</summary>
    public class StatusEffectDamageTests : StatisticTestBase {

        private static readonly UniqueId Caster = UniqueId.FromKey("test.caster");

        private TestGame _game;
        private ResourceStatisticDefinition _health;

        [SetUp]
        public void SetUp() {
            _game = TestGame.Create();
            _health = Resource("Health", 100f);
        }

        [TearDown]
        public void TearDown() {
            _game.Dispose();
        }

        private StatusEffectDefinition Effect(string name, StatusEffectSettings settings, params StatusEffectPart[] parts) {
            var definition = Made(ScriptableObject.CreateInstance<StatusEffectDefinition>());
            definition.name = name;
            Set(definition, "_uniqueId", UniqueId.FromKey("test.effect." + name));
            definition.SetSettings(settings);
            foreach (var part in parts) definition.AddPart(part);
            return definition;
        }

        private HitInfo HitOn(ResourceStatisticDefinition target, float amount, EntityRef attacker = default, params TagDefinition[] tags) {
            return new HitInfo(new[] { new StatisticDamage(target, amount) }, tags, null, attacker);
        }

        // ---- periodic damage through the pipeline ----

        [Test]
        public void Periodic_damage_is_reduced_by_a_resistance_to_its_damage_type() {
            var poison = Tag("Poison");
            var resists = new Resists();
            Set(resists, "_damageType", poison);
            var model = Model(_game, _health, Value("PoisonRes", 0.5f, resists));
            var effect = Effect("Venom", new StatusEffectSettings().WithDuration(5f), new PeriodicPart(_health, PeriodicKind.Damage, 1f, 10f).OfType(poison));

            model.StatusEffects.Apply(effect, Caster);
            _game.Advance(1.05f);

            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(95f).Within(0.01f));
        }

        [Test]
        public void Periodic_damage_that_bypasses_mitigation_ignores_resistances() {
            var poison = Tag("Poison");
            var resists = new Resists();
            Set(resists, "_damageType", poison);
            var model = Model(_game, _health, Value("PoisonRes", 0.5f, resists));
            var effect = Effect("Venom", new StatusEffectSettings().WithDuration(5f), new PeriodicPart(_health, PeriodicKind.Damage, 1f, 10f).OfType(poison).Bypassing());

            model.StatusEffects.Apply(effect, Caster);
            _game.Advance(1.05f);

            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(90f).Within(0.01f));
        }

        [Test]
        public void Periodic_damage_goes_through_a_shield_in_front_of_the_resource() {
            var shield = Resource("Shield", 30f, new DamageOrder(0, _health));
            var model = Model(_game, _health, shield);
            var effect = Effect("Burn", new StatusEffectSettings().WithDuration(5f), new PeriodicPart(_health, PeriodicKind.Damage, 1f, 10f));

            model.StatusEffects.Apply(effect, Caster);
            _game.Advance(1.05f);

            Assert.That(model.Statistics.Get(shield).Current, Is.EqualTo(20f).Within(0.01f));
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(100f));
        }

        [Test]
        public void Periodic_damage_is_not_a_hit_to_react_to_but_is_damage() {
            var model = Model(_game, _health);
            var hits = 0;
            var damaged = new System.Collections.Generic.List<EntityDamaged>();
            model.Damage.Hit += _ => hits++;
            _game.Root.Events.Subscribe<EntityDamaged>(_game.Root.Lifetime, damaged.Add);
            var effect = Effect("Poison", new StatusEffectSettings().WithDuration(5f), new PeriodicPart(_health, PeriodicKind.Damage, 1f, 5f));

            model.StatusEffects.Apply(effect, Caster);
            _game.Advance(1.05f);

            Assert.That(hits, Is.EqualTo(0), "no flinch or knockback from a poison tick");
            Assert.That(damaged.Count, Is.EqualTo(1));
            Assert.That(damaged[0].Attacker, Is.EqualTo(Caster));
        }

        // ---- interceptor part ----

        [Test]
        public void A_block_part_takes_hits_while_the_effect_lasts_and_the_interceptor_goes_with_it() {
            var model = Model(_game, _health);
            var effect = Effect("Block", new StatusEffectSettings(), new InterceptorPart(InterceptorMode.Block).WithoutCharge());

            var instance = model.StatusEffects.Apply(effect, Caster);
            Assert.That(model.Damage.InterceptorCount, Is.EqualTo(1));
            Assert.That(model.Damage.Receive(HitOn(_health, 10f)).Intercepted, Is.True);
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(100f));

            model.StatusEffects.Remove(instance);

            Assert.That(model.Damage.InterceptorCount, Is.EqualTo(0));
            model.Damage.Receive(HitOn(_health, 10f));
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(90f));
        }

        [Test]
        public void An_effect_with_charges_takes_that_many_hits_and_then_ends() {
            var model = Model(_game, _health);
            var effect = Effect("Ward", new StatusEffectSettings().WithDuration(0f, 2), new InterceptorPart(InterceptorMode.Block));

            model.StatusEffects.Apply(effect, Caster);
            model.Damage.Receive(HitOn(_health, 10f));
            model.Damage.Receive(HitOn(_health, 10f));
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(100f));
            Assert.That(model.StatusEffects.Has(effect), Is.False, "the second hit used the last charge");

            model.Damage.Receive(HitOn(_health, 10f));
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(90f));
        }

        [Test]
        public void An_interceptor_that_names_tags_takes_only_those_hits() {
            var fire = Tag("Fire");
            var model = Model(_game, _health);
            var effect = Effect("Fire Ward", new StatusEffectSettings(), new InterceptorPart(InterceptorMode.Block).OnlyFor(TagQuery.MustHave(fire)).WithoutCharge());
            model.StatusEffects.Apply(effect, Caster);

            model.Damage.Receive(HitOn(_health, 10f));
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(90f));

            model.Damage.Receive(HitOn(_health, 10f, default, fire));
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(90f));
        }

        [Test]
        public void Preview_reports_an_interceptor_part_taking_the_hit_without_using_a_charge() {
            var model = Model(_game, _health);
            var effect = Effect("Ward", new StatusEffectSettings().WithDuration(0f, 1), new InterceptorPart(InterceptorMode.Block));
            var instance = model.StatusEffects.Apply(effect, Caster);

            var preview = model.Damage.Preview(HitOn(_health, 10f));

            Assert.That(preview.Intercepted, Is.True);
            Assert.That(instance.Charges, Is.EqualTo(1));
        }

        [Test]
        public void A_reflect_part_sends_a_share_of_the_damage_back_to_the_attacker_and_takes_none() {
            var attacker = Model(_game, _health);
            var defender = Model(_game, _health);
            var effect = Effect("Thorns", new StatusEffectSettings(), new InterceptorPart(InterceptorMode.Block).Reflecting(0.5f).WithoutCharge());
            defender.StatusEffects.Apply(effect, Caster);

            defender.Damage.Receive(HitOn(_health, 20f, new EntityRef(attacker)));

            Assert.That(defender.Statistics.Get(_health).Current, Is.EqualTo(100f));
            Assert.That(attacker.Statistics.Get(_health).Current, Is.EqualTo(90f));
        }

        [Test]
        public void Two_reflects_facing_each_other_do_not_bounce_forever() {
            var a = Model(_game, _health);
            var b = Model(_game, _health);
            var thorns = Effect("Thorns", new StatusEffectSettings(), new InterceptorPart(InterceptorMode.Block).Reflecting(1f).WithoutCharge());
            a.StatusEffects.Apply(thorns, Caster);
            b.StatusEffects.Apply(thorns, Caster);

            b.Damage.Receive(HitOn(_health, 10f, new EntityRef(a)));

            Assert.That(b.Statistics.Get(_health).Current, Is.EqualTo(100f));
            Assert.That(a.Statistics.Get(_health).Current, Is.EqualTo(90f), "the reflected hit lands on a, and a's own reflect does not answer it");
        }
    }
}
