using System.Collections.Generic;
using BBUnity.Combat;
using BBUnity.Entities;
using BBUnity.Entities.Building;
using BBUnity.Magnitudes;
using BBUnity.Tags;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Statistics.Tests {

    /// <summary>An entity builds its model, the statistic controller reads it, and combat damages through it.</summary>
    public class EntityStatisticsHostTests : StatisticTestBase {

        private sealed class TestEntity : Entity { }

        private TestGame _game;
        private readonly List<GameObject> _objects = new List<GameObject>();

        [SetUp]
        public void SetUp() {
            _game = TestGame.Create();
        }

        [TearDown]
        public void TearDown() {
            foreach (var made in _objects) { if (made != null) Object.DestroyImmediate(made); }
            _objects.Clear();
            _game.Dispose();
        }

        // The entity is made inactive so its definition is set before it wakes, as a prefab's is.
        private GameObject Spawn(EntityDefinition definition, bool combat = true, System.Action<DamageController> configure = null) {
            var go = new GameObject("Entity");
            _objects.Add(go);
            go.SetActive(false);
            var entity = go.AddComponent<TestEntity>();
            entity.SourceDefinition = definition;
            if (combat) {
                var controller = go.AddComponent<DamageController>();
                if (configure != null) configure(controller);
            } else {
                go.AddComponent<StatisticController>();
            }
            go.SetActive(true);
            return go;
        }

        private static HitInfo Hit(params StatisticDamage[] damages) {
            return new HitInfo(new List<StatisticDamage>(damages));
        }

        [Test]
        public void An_entity_builds_its_model_from_its_definition_when_it_wakes() {
            var health = Resource("Health", 100f);
            var go = Spawn(Entity(new[] { new StatisticEntry(health) }), combat: false);

            var model = go.GetComponent<Entity>().Model;

            Assert.That(model, Is.Not.Null);
            Assert.That(model.Id.IsValid, Is.True);
            Assert.That(go.GetComponent<StatisticController>().Get(health).Current, Is.EqualTo(100f));
        }

        [Test]
        public void An_entity_with_no_session_has_no_model_and_reads_give_nothing() {
            _game.Dispose();
            _game = TestGame.Create(startSession: false);
            var health = Resource("Health", 100f);

            var go = Spawn(Entity(new[] { new StatisticEntry(health) }), combat: false);
            var controller = go.GetComponent<StatisticController>();

            Assert.That(go.GetComponent<Entity>().Model, Is.Null);
            Assert.That(controller.Get(health), Is.Null);
            Assert.That(controller.ValueOf(health), Is.EqualTo(0f));
        }

        [Test]
        public void An_entity_that_is_told_not_to_make_a_model_makes_none() {
            var health = Resource("Health", 100f);
            var go = new GameObject("Entity");
            _objects.Add(go);
            go.SetActive(false);
            var entity = go.AddComponent<TestEntity>();
            Set(entity, "_createModel", false);
            entity.SourceDefinition = Entity(new[] { new StatisticEntry(health) });
            go.SetActive(true);

            Assert.That(entity.EnsureModel(), Is.Null);
        }

        [Test]
        public void Destroying_the_entity_ends_the_model_it_made() {
            var go = Spawn(Entity(null));
            var model = go.GetComponent<Entity>().Model;

            Object.DestroyImmediate(go);

            Assert.That(model.IsAlive, Is.False);
        }

        [Test]
        public void A_hit_damages_the_resource_it_names() {
            var health = Resource("Health", 100f);
            var go = Spawn(Entity(new[] { new StatisticEntry(health) }));

            go.GetComponent<DamageController>().Receive(Hit(new StatisticDamage(health, 30f)));

            Assert.That(go.GetComponent<StatisticController>().ValueOf(health), Is.EqualTo(70f));
        }

        [Test]
        public void A_resource_ignores_damage_while_the_entity_has_the_tag_its_trait_names() {
            var immune = Tag("PoiseImmune");
            var ignores = new IgnoresDamageWhile();
            Set(ignores, "_while", TagQuery.MustHave(immune));
            var poise = Resource("Poise", 50f, ignores);
            var go = Spawn(Entity(new[] { new StatisticEntry(poise) }));
            var combat = go.GetComponent<DamageController>();
            var source = Source("armor");

            combat.Tags.Add(immune, source);
            combat.Receive(Hit(new StatisticDamage(poise, 20f)));
            Assert.That(combat.ValueOf(poise), Is.EqualTo(50f), "immune");

            combat.Tags.Remove(immune, source);
            combat.Receive(Hit(new StatisticDamage(poise, 20f)));
            Assert.That(combat.ValueOf(poise), Is.EqualTo(30f), "no longer immune");
        }

        [Test]
        public void An_ignores_damage_trait_with_no_tags_does_not_make_the_resource_immune() {
            var poise = Resource("Poise", 50f, new IgnoresDamageWhile());
            var go = Spawn(Entity(new[] { new StatisticEntry(poise) }));
            var combat = go.GetComponent<DamageController>();

            combat.Receive(Hit(new StatisticDamage(poise, 20f)));

            Assert.That(combat.ValueOf(poise), Is.EqualTo(30f));
        }

        [Test]
        public void Enough_damage_grants_the_flinch_tag_and_resetting_the_thresholds_takes_it_back() {
            var flinched = Tag("Flinched");
            var poise = Resource("Poise", 1000f, new StatisticThresholds(new StatisticThreshold("Flinched", new AccumulatedChange(30f, 0f), new StatisticThresholdGrantTag(flinched))));
            var go = Spawn(Entity(new[] { new StatisticEntry(poise) }));
            var combat = go.GetComponent<DamageController>();

            combat.Receive(Hit(new StatisticDamage(poise, 20f)));
            Assert.That(combat.Tags.Has(flinched), Is.False, "not yet");

            combat.Receive(Hit(new StatisticDamage(poise, 20f)));
            Assert.That(combat.Tags.Has(flinched), Is.True, "flinched");

            combat.Statistics.ResetThresholds(poise);
            Assert.That(combat.Tags.Has(flinched), Is.False, "released");

            combat.Receive(Hit(new StatisticDamage(poise, 20f)));
            Assert.That(combat.Tags.Has(flinched), Is.False, "the count started again");
        }

        [Test]
        public void Statistic_magnitudes_read_the_attackers_statistic_through_its_definition() {
            var strength = Value("Strength", 40f);
            var go = Spawn(Entity(new[] { new StatisticEntry(strength) }));
            var controller = go.GetComponent<StatisticController>();
            var plain = new StatisticMagnitude();
            Set(plain, "_definition", strength);
            var half = new StatisticPercentageMagnitude();
            Set(half, "_definition", strength);
            Set(half, "_percentage", 0.5f);

            Assert.That(plain.Resolve(controller), Is.EqualTo(40));
            Assert.That(half.ResolveFloat(new MagnitudeContext(controller)), Is.EqualTo(20f));
        }

        [Test]
        public void A_damage_entry_resolves_its_amount_from_the_attacker() {
            var health = Resource("Health", 100f);
            var strength = Value("Strength", 40f);
            var go = Spawn(Entity(new[] { new StatisticEntry(health), new StatisticEntry(strength) }));
            var magnitude = new StatisticPercentageMagnitude();
            Set(magnitude, "_definition", strength);
            Set(magnitude, "_percentage", 0.25f);
            var entry = new DamageEntry();
            Set(entry, "_target", health);
            Set(entry, "_damageValue", magnitude);

            Assert.That(entry.Target, Is.SameAs(health));
            Assert.That(entry.ResolveAmount(go.GetComponent<StatisticController>()), Is.EqualTo(10f));
        }
    }
}
