using System.Collections.Generic;
using System.Linq;
using BBUnity.Support.Validation;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Statistics.Tests {

    /// <summary>The Skeleton and Brute example: one Health definition, a Skeleton set, and a Brute set that inherits it.</summary>
    public class StatisticSetLayeringTests {

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown() {
            foreach (var made in _made) { if (made != null) Object.DestroyImmediate(made); }
            _made.Clear();
        }

        private ResourceStatisticDefinition Resource(string name) {
            var definition = ScriptableObject.CreateInstance<ResourceStatisticDefinition>();
            definition.name = name;
            _made.Add(definition);
            return definition;
        }

        private StatisticSetDefinition Set(string name) {
            var set = ScriptableObject.CreateInstance<StatisticSetDefinition>();
            set.name = name;
            _made.Add(set);
            return set;
        }

        private static StatisticEntry EntryFor(IReadOnlyList<StatisticEntry> entries, StatisticDefinition definition) {
            return entries.Single(e => e.Definition == definition);
        }

        private static List<ValidationIssue> Issues(StatisticSetDefinition set) { return ((IValidatable)set).Validate(); }

        [Test]
        public void The_brute_set_inherits_the_skeleton_set_and_overrides_the_maximum_of_health() {
            var health = Resource("Health");
            var poise = Resource("Poise");
            var skeleton = Set("Skeleton");
            skeleton.Add(new StatisticEntry(health).WithRange(0f, 50f));
            skeleton.Add(new StatisticEntry(poise));
            var brute = Set("Skeleton Brute");
            brute.SetParent(skeleton);
            brute.Add(new StatisticEntry(health).WithRange(0f, 120f));

            Assert.That(EntryFor(skeleton.Entries, health).Maximum, Is.EqualTo(50f));
            Assert.That(EntryFor(brute.Entries, health).Maximum, Is.EqualTo(120f));
            Assert.That(brute.Entries.Count, Is.EqualTo(2), "Poise is inherited");
            Assert.That(brute.Entries[0].Definition, Is.SameAs(health), "the replaced entry keeps its place");
            Assert.That(Issues(brute), Is.Empty);
        }

        [Test]
        public void A_child_set_adds_statistics_and_keeps_every_one_of_its_parent() {
            var health = Resource("Health");
            var poise = Resource("Poise");
            var mana = Resource("Mana");
            var skeleton = Set("Skeleton");
            skeleton.Add(new StatisticEntry(health));
            skeleton.Add(new StatisticEntry(poise));
            var mage = Set("Skeleton Mage");
            mage.SetParent(skeleton);
            mage.Add(new StatisticEntry(mana));

            Assert.That(mage.Entries.Select(e => e.Definition), Is.EqualTo(new StatisticDefinition[] { health, poise, mana }));
        }

        [Test]
        public void A_set_with_no_parent_lists_exactly_its_own_entries() {
            var health = Resource("Health");
            var set = Set("Alone");
            set.Add(new StatisticEntry(health));

            Assert.That(set.Entries, Is.EqualTo(set.OwnEntries));
        }

        [Test]
        public void Changing_the_parent_set_reaches_the_child() {
            var health = Resource("Health");
            var parent = Set("Parent");
            var child = Set("Child");
            child.SetParent(parent);
            Assert.That(child.Entries, Is.Empty);

            parent.Add(new StatisticEntry(health));

            Assert.That(child.Entries.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_cycle_of_parent_sets_is_an_error_and_does_not_hang() {
            var a = Set("A");
            var b = Set("B");
            a.SetParent(b);
            b.SetParent(a);

            Assert.That(Issues(a).Any(i => i.Severity == ValidationSeverity.Error && i.Message.Contains("cycle")), Is.True);
            Assert.That(a.Entries, Is.Empty);
        }

        [Test]
        public void An_entry_for_a_statistic_the_parent_no_longer_lists_is_simply_the_childs_own() {
            var health = Resource("Health");
            var parent = Set("Parent");
            var entry = new StatisticEntry(health, 50f);
            parent.Add(new StatisticEntry(health));
            var child = Set("Child");
            child.SetParent(parent);
            child.Add(entry);
            parent.Remove(parent.OwnEntries[0]);

            Assert.That(child.Entries, Is.EqualTo(new[] { entry }));
            Assert.That(Issues(child), Is.Empty, "nothing is orphaned: a replacement with nothing to replace is just an addition");
        }

        [Test]
        public void Effectors_and_thresholds_get_distinct_ids_when_their_trait_is_added() {
            var poise = Resource("Poise");
            var first = new RegenerationEffector(1f, 1f);
            var second = new RegenerationEffector(2f, 1f);
            var flinch = new StatisticThreshold("Flinched", new AtMinimum(), new StatisticThresholdRaiseEvent());
            poise.AddTrait(new Regenerating(first, second));
            poise.AddTrait(new StatisticThresholds(flinch));

            var ids = new[] { first.Id, second.Id, flinch.Id };

            Assert.That(ids.All(id => id.IsValid), Is.True);
            Assert.That(ids.Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void Items_nested_two_levels_deep_get_ids_too() {
            var poise = Resource("Poise");
            var condition = new AtMinimum();
            var reaction = new StatisticThresholdRaiseEvent();
            poise.AddTrait(new StatisticThresholds(new StatisticThreshold("Staggered", condition, reaction)));

            Assert.That(condition.Id.IsValid, Is.True);
            Assert.That(reaction.Id.IsValid, Is.True);
            Assert.That(condition.Id, Is.Not.EqualTo(reaction.Id));
        }

        [Test]
        public void A_threshold_copied_with_its_id_gets_a_new_one_when_the_ids_are_repaired() {
            var poise = Resource("Poise");
            var original = new StatisticThreshold("Flinched", new AtMinimum(), new StatisticThresholdRaiseEvent());
            var copy = new StatisticThreshold("Flinched copy", new AtMinimum(), new StatisticThresholdRaiseEvent());
            poise.AddTrait(new StatisticThresholds(original, copy));
            copy.UseId(original.Id);
            Assert.That(poise.CountItemsNeedingIds(), Is.EqualTo(1));

            Assert.That(poise.EnsureItemIds(), Is.True);

            Assert.That(copy.Id, Is.Not.EqualTo(original.Id));
            Assert.That(poise.CountItemsNeedingIds(), Is.EqualTo(0));
        }
    }
}
