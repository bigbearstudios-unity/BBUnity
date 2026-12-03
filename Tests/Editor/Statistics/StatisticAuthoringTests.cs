using System.Collections.Generic;
using System.Linq;
using BBUnity.Composition;
using BBUnity.Entities.Building;
using NUnit.Framework;
using UnityEngine;
using BBUnity.Statistics;

namespace BBUnity.Editor.Statistics.Tests {

    /// <summary>The logic behind the statistic set panel, the entity's resolved statistics and the statistics browser's "used by".</summary>
    public class StatisticAuthoringTests {

        private readonly List<Object> _made = new List<Object>();
        private ResourceStatisticDefinition _health;
        private ResourceStatisticDefinition _poise;
        private StatisticThreshold _flinch;

        [SetUp]
        public void SetUp() {
            _flinch = new StatisticThreshold("Flinched", new AccumulatedChange(20f, 0f), new StatisticThresholdRaiseEvent());
            _poise = Resource("Poise", new StatisticThresholds(_flinch));
            _health = Resource("Health");
        }

        [TearDown]
        public void TearDown() {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private ResourceStatisticDefinition Resource(string name, params StatisticTrait[] traits) {
            var definition = ScriptableObject.CreateInstance<ResourceStatisticDefinition>();
            definition.name = name;
            foreach (var trait in traits) definition.AddTrait(trait);
            _made.Add(definition);
            return definition;
        }

        private StatisticSetDefinition Set(string name, StatisticSetDefinition parent, params StatisticEntry[] entries) {
            var set = ScriptableObject.CreateInstance<StatisticSetDefinition>();
            set.name = name;
            if (parent != null) set.SetParent(parent);
            foreach (var entry in entries) set.Add(entry);
            _made.Add(set);
            return set;
        }

        private EntityDefinition Entity(string name, StatisticSetDefinition set) {
            var entity = ScriptableObject.CreateInstance<EntityDefinition>();
            entity.name = name;
            entity.SetStatisticSet(set);
            _made.Add(entity);
            return entity;
        }

        private StatisticSetDefinition Skeleton() {
            return Set("Skeleton", null, new StatisticEntry(_health).WithRange(0f, 50f), new StatisticEntry(_poise));
        }

        private static StatisticSetRow RowFor(List<StatisticSetRow> rows, StatisticDefinition statistic) {
            return rows.Single(row => row.Statistic == statistic);
        }

        // ---- set layers ----

        [Test]
        public void A_child_set_shows_the_parents_statistics_as_inherited_and_its_own_as_own() {
            var skeleton = Skeleton();
            var mana = Resource("Mana");
            var brute = Set("Brute", skeleton, new StatisticEntry(mana));

            var rows = StatisticSetLayers.Build(brute);

            Assert.That(RowFor(rows, _health).State, Is.EqualTo(StatisticSetState.Inherited));
            Assert.That(RowFor(rows, _health).Origin, Is.SameAs(skeleton));
            Assert.That(RowFor(rows, mana).State, Is.EqualTo(StatisticSetState.Own));
            Assert.That(rows.Count, Is.EqualTo(3));
        }

        [Test]
        public void Overriding_copies_the_parents_entry_and_leaves_the_parent_alone() {
            var skeleton = Skeleton();
            var brute = Set("Brute", skeleton);
            var inherited = RowFor(StatisticSetLayers.Build(brute), _health).Inherited;

            var copy = StatisticSetLayers.Override(brute, inherited);
            copy.WithRange(0f, 120f);

            Assert.That(RowFor(StatisticSetLayers.Build(brute), _health).State, Is.EqualTo(StatisticSetState.Overridden));
            Assert.That(brute.Entries.Single(e => e.Definition == _health).Maximum, Is.EqualTo(120f));
            Assert.That(skeleton.Entries.Single(e => e.Definition == _health).Maximum, Is.EqualTo(50f), "the parent is untouched");
        }

        [Test]
        public void A_copied_entry_keeps_its_replaced_items_and_their_ids_and_is_independent() {
            var original = new StatisticEntry(_poise).OverrideItem(_flinch, new StatisticThreshold("Flinched", new AccumulatedChange(40f, 0f), new StatisticThresholdRaiseEvent()));

            var copy = original.Clone();

            Assert.That(copy.ItemOverrides.Count, Is.EqualTo(1));
            Assert.That(copy.ItemOverrides[0], Is.Not.SameAs(original.ItemOverrides[0]));
            Assert.That(copy.ItemOverrides[0].Id, Is.EqualTo(original.ItemOverrides[0].Id));
            Assert.That(copy.ItemOverrides[0].OverridesInherited, Is.True);
        }

        [Test]
        public void Reverting_brings_the_parents_entry_back() {
            var skeleton = Skeleton();
            var brute = Set("Brute", skeleton);
            var copy = StatisticSetLayers.Override(brute, RowFor(StatisticSetLayers.Build(brute), _health).Inherited);

            StatisticSetLayers.RevertToParent(brute, copy);
            Assert.That(RowFor(StatisticSetLayers.Build(brute), _health).State, Is.EqualTo(StatisticSetState.Inherited));
            Assert.That(brute.Entries.Any(e => e.Definition == _poise), Is.True, "a set never loses a statistic of its parent");
        }

        [Test]
        public void The_origin_of_an_inherited_statistic_is_the_nearest_set_that_lists_it() {
            var skeleton = Skeleton();
            var brute = Set("Brute", skeleton, new StatisticEntry(_health).WithRange(0f, 120f));
            var boss = Set("Boss", brute);

            Assert.That(StatisticSetLayers.OriginOf(boss, _health), Is.SameAs(brute));
            Assert.That(StatisticSetLayers.OriginOf(boss, _poise), Is.SameAs(skeleton));
            Assert.That(StatisticSetLayers.OriginOf(boss, Resource("Other")), Is.Null);
        }

        [Test]
        public void A_parent_cycle_does_not_hang_the_view() {
            var a = Set("A", null, new StatisticEntry(_health));
            var b = Set("B", a);
            a.SetParent(b);

            Assert.DoesNotThrow(() => StatisticSetLayers.Build(a));
            Assert.DoesNotThrow(() => StatisticSetLayers.OriginOf(a, _poise));
        }

        // ---- the entity's view ----

        [Test]
        public void An_entity_shows_each_statistic_with_its_numbers_its_set_and_the_items_it_replaces() {
            var skeleton = Skeleton();
            var brute = Set("Brute", skeleton,
                new StatisticEntry(_health).WithRange(0f, 120f),
                new StatisticEntry(_poise).OverrideItem(_flinch, new StatisticThreshold("Flinched", new AccumulatedChange(40f, 0f), new StatisticThresholdRaiseEvent())));

            var rows = EntityStatisticsView.Build(Entity("Skeleton Brute", brute));

            var health = rows.Single(r => r.Statistic == _health);
            var poise = rows.Single(r => r.Statistic == _poise);
            Assert.That(health.Kind, Is.EqualTo("Resource"));
            Assert.That(health.Numbers, Is.EqualTo("0 to 120"));
            Assert.That(health.Origin, Is.SameAs(brute));
            Assert.That(poise.Origin, Is.SameAs(brute));
            Assert.That(poise.ReplacedItems.Single(), Does.Contain("Flinched"));
            Assert.That(rows.SelectMany(r => r.Problems), Is.Empty);
        }

        [Test]
        public void An_entity_with_no_set_shows_nothing() {
            Assert.That(EntityStatisticsView.Build(Entity("Bare", null)), Is.Empty);
        }

        [Test]
        public void A_replacement_of_an_item_the_statistic_does_not_have_shows_as_a_problem() {
            var stranger = new StatisticThreshold("Elsewhere", new AccumulatedChange(40f, 0f), new StatisticThresholdRaiseEvent());
            Resource("Other", new StatisticThresholds(stranger));
            var set = Set("Brute", null, new StatisticEntry(_poise).OverrideItem(stranger, new StatisticThreshold("Elsewhere", new AccumulatedChange(1f, 0f), new StatisticThresholdRaiseEvent())));

            var rows = EntityStatisticsView.Build(Entity("Brute", set));

            Assert.That(rows.Single().Problems.Single(), Does.Contain("does not have"));
        }

        [Test]
        public void A_value_statistic_shows_its_base_value_or_the_entrys_own() {
            var strength = ScriptableObject.CreateInstance<ValueStatisticDefinition>();
            strength.name = "Strength";
            _made.Add(strength);

            Assert.That(EntityStatisticsView.Numbers(new StatisticEntry(strength)), Does.StartWith("base "));
            Assert.That(EntityStatisticsView.Numbers(new StatisticEntry(strength, 12f)), Is.EqualTo("base 12"));
        }

        // ---- used by ----

        [Test]
        public void The_browser_finds_the_sets_that_list_a_statistic_and_the_entities_that_end_up_with_it() {
            var skeleton = Skeleton();
            var brute = Set("Brute", skeleton);
            var other = Set("Other", null);
            var skeletonEntity = Entity("Skeleton", skeleton);
            var bruteEntity = Entity("Brute", brute);
            var bare = Entity("Bare", null);
            var sets = new[] { skeleton, brute, other };
            var entities = new[] { skeletonEntity, bruteEntity, bare };

            Assert.That(StatisticUsage.SetsListing(_health, sets), Is.EquivalentTo(new[] { skeleton }), "the child only inherits it");
            Assert.That(StatisticUsage.EntitiesWith(_health, entities), Is.EquivalentTo(new[] { skeletonEntity, bruteEntity }));
            Assert.That(StatisticUsage.EntitiesUsing(skeleton, entities), Is.EquivalentTo(new[] { skeletonEntity, bruteEntity }), "through the child");
            Assert.That(StatisticUsage.EntitiesUsing(brute, entities), Is.EquivalentTo(new[] { bruteEntity }));
        }
    }
}
