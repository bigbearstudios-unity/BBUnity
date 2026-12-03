using System.Collections.Generic;
using System.Linq;
using BBUnity.Composition;
using BBUnity.Entities.Building;
using BBUnity.Support.Validation;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Statistics.Tests {

    /// <summary>
    /// The Skeleton and Brute example through an entity: one Poise definition with a flinch threshold, a Skeleton set that uses it
    /// as it is, and a Brute set that inherits the Skeleton and replaces the flinch threshold (or just its condition) for the Brute alone.
    /// </summary>
    public class StatisticOverrideTests : StatisticTestBase {

        private StatisticThreshold _flinch;
        private ResourceStatisticDefinition _health;
        private ResourceStatisticDefinition _poise;

        [SetUp]
        public void SetUp() {
            _flinch = new StatisticThreshold("Flinched", new AccumulatedChange(20f, 0f), new StatisticThresholdRaiseEvent());
            _poise = Resource("Poise", 100f, new StatisticThresholds(_flinch));
            _health = Resource("Health", 100f);
        }

        private StatisticSetDefinition Set(string name, StatisticSetDefinition parent, params StatisticEntry[] entries) {
            var set = SetOf(entries);
            set.name = name;
            if (parent != null) set.SetParent(parent);
            return set;
        }

        private EntityDefinition EntityWith(StatisticSetDefinition set) {
            var entity = Entity(null);
            entity.SetStatisticSet(set);
            return entity;
        }

        // The skeleton set: Health up to 50, Poise as the definition has it. The brute set inherits it.
        private StatisticSetDefinition Skeleton() {
            return Set("Skeleton", null, new StatisticEntry(_health).WithRange(0f, 50f), new StatisticEntry(_poise));
        }

        [Test]
        public void A_brute_has_its_own_maximum_and_flinch_threshold_from_the_same_definitions_as_a_skeleton() {
            var skeletonSet = Skeleton();
            var bruteSet = Set("Brute", skeletonSet,
                new StatisticEntry(_health).WithRange(0f, 120f),
                new StatisticEntry(_poise).OverrideItem(_flinch, new StatisticThreshold("Flinched", new AccumulatedChange(40f, 0f), new StatisticThresholdRaiseEvent())));

            using (var game = TestGame.Create()) {
                var skeleton = Build(game, EntityWith(skeletonSet));
                var brute = Build(game, EntityWith(bruteSet));
                int skeletonFlinches = 0, bruteFlinches = 0;
                skeleton.Statistics.ThresholdReached += reached => skeletonFlinches++;
                brute.Statistics.ThresholdReached += reached => bruteFlinches++;

                Assert.That(skeleton.Statistics.Get(_health).Maximum.Value, Is.EqualTo(50f));
                Assert.That(brute.Statistics.Get(_health).Maximum.Value, Is.EqualTo(120f));

                skeleton.Statistics.Get(_poise).Damage(30f);
                brute.Statistics.Get(_poise).Damage(30f);
                Assert.That(skeletonFlinches, Is.EqualTo(1), "30 is past the skeleton's 20");
                Assert.That(bruteFlinches, Is.EqualTo(0), "30 is under the brute's 40");

                brute.Statistics.Get(_poise).Damage(15f);
                Assert.That(bruteFlinches, Is.EqualTo(1), "45 is past the brute's 40");
            }
        }

        [Test]
        public void Only_the_condition_of_a_threshold_can_be_replaced_and_the_rest_of_the_threshold_stays() {
            var bruteSet = Set("Brute", Skeleton(),
                new StatisticEntry(_poise).OverrideItem(_flinch.Condition, new AccumulatedChange(40f, 0f)));

            using (var game = TestGame.Create()) {
                var brute = Build(game, EntityWith(bruteSet));
                StatisticThresholdReached reached = default;
                var flinches = 0;
                brute.Statistics.ThresholdReached += e => { reached = e; flinches++; };

                brute.Statistics.Get(_poise).Damage(30f);
                Assert.That(flinches, Is.EqualTo(0));
                brute.Statistics.Get(_poise).Damage(15f);

                Assert.That(flinches, Is.EqualTo(1));
                Assert.That(reached.Threshold, Is.EqualTo("Flinched"), "the threshold keeps its name and reactions");
            }
        }

        [Test]
        public void A_replacement_does_not_change_the_definition_or_other_entities() {
            var bruteSet = Set("Brute", Skeleton(),
                new StatisticEntry(_poise).OverrideItem(_flinch, new StatisticThreshold("Flinched", new AccumulatedChange(40f, 0f), new StatisticThresholdRaiseEvent())));

            using (var game = TestGame.Create()) {
                Build(game, EntityWith(bruteSet));
                var skeleton = Build(game, EntityWith(Skeleton()));
                var flinches = 0;
                skeleton.Statistics.ThresholdReached += e => flinches++;

                skeleton.Statistics.Get(_poise).Damage(25f);

                Assert.That(flinches, Is.EqualTo(1));
                Assert.That(((AccumulatedChange)_flinch.Condition).Id.IsValid, Is.True);
                Assert.That(_poise.Get<StatisticThresholds>().Items[0], Is.SameAs(_flinch));
            }
        }

        [Test]
        public void A_replacement_takes_the_id_of_the_item_it_replaces_and_is_flagged_as_an_override() {
            var replacement = new StatisticThreshold("Flinched", new AccumulatedChange(40f, 0f), new StatisticThresholdRaiseEvent());

            var entry = new StatisticEntry(_poise).OverrideItem(_flinch, replacement);

            Assert.That(replacement.Id, Is.EqualTo(_flinch.Id));
            Assert.That(replacement.OverridesInherited, Is.True);
            Assert.That(entry.ItemOverrides.Single(), Is.SameAs(replacement));
        }

        [Test]
        public void Replacing_the_same_item_twice_keeps_only_the_last_replacement() {
            var first = new StatisticThreshold("First", new AccumulatedChange(40f, 0f), new StatisticThresholdRaiseEvent());
            var second = new StatisticThreshold("Second", new AccumulatedChange(60f, 0f), new StatisticThresholdRaiseEvent());

            var entry = new StatisticEntry(_poise).OverrideItem(_flinch, first).OverrideItem(_flinch, second);

            Assert.That(entry.ItemOverrides.Single(), Is.SameAs(second));
        }

        [Test]
        public void A_regeneration_effector_can_be_replaced_too() {
            var original = new RegenerationEffector(1f, 1f);
            var mana = Resource("Mana", 100f, new Regenerating(original));
            var set = Set("Fast", null, new StatisticEntry(mana).OverrideItem(original, new RegenerationEffector(10f, 1f)));

            using (var game = TestGame.Create()) {
                var model = Build(game, EntityWith(set));
                var resource = model.Statistics.Get(mana);
                resource.Damage(50f);

                game.Advance(1.05f);

                Assert.That(resource.Current, Is.EqualTo(60f).Within(0.01f), "regenerates 10 a second, not the definition's 1");
            }
        }

        [Test]
        public void A_replacement_of_an_item_the_statistic_does_not_have_warns() {
            var stranger = new StatisticThreshold("Elsewhere", new AccumulatedChange(40f, 0f), new StatisticThresholdRaiseEvent());
            Resource("Other", 100f, new StatisticThresholds(stranger));
            var set = Set("Brute", null, new StatisticEntry(_poise).OverrideItem(stranger, new StatisticThreshold("Elsewhere", new AccumulatedChange(1f, 0f), new StatisticThresholdRaiseEvent())));

            var issues = ((IValidatable)set).Validate();

            Assert.That(issues.Count, Is.EqualTo(1));
            Assert.That(issues[0].Severity, Is.EqualTo(ValidationSeverity.Warning));
            Assert.That(issues[0].Message, Does.Contain("does not have"));
        }

        [Test]
        public void A_replacement_of_another_kind_than_the_item_warns() {
            var set = Set("Brute", null, new StatisticEntry(_poise).OverrideItem(_flinch.Condition, new StatisticThresholdRaiseEvent()));

            var issues = ((IValidatable)set).Validate();

            Assert.That(issues.Single().Message, Does.Contain("cannot take its place"));
        }

        [Test]
        public void A_set_with_valid_replacements_has_no_warnings() {
            var set = Set("Brute", Skeleton(),
                new StatisticEntry(_poise).OverrideItem(_flinch, new StatisticThreshold("Flinched", new AccumulatedChange(40f, 0f), new StatisticThresholdRaiseEvent())));

            Assert.That(((IValidatable)set).Validate(), Is.Empty);
        }

        [Test]
        public void A_copy_for_replacement_keeps_nested_ids_so_a_part_of_it_can_be_replaced_again() {
            var copy = ItemOverrides.ReplacementFor(_flinch);

            Assert.That(copy, Is.Not.SameAs(_flinch));
            Assert.That(copy.Id, Is.EqualTo(_flinch.Id));
            Assert.That(copy.Condition, Is.Not.SameAs(_flinch.Condition));
            Assert.That(copy.Condition.Id, Is.EqualTo(_flinch.Condition.Id));
            Assert.That(copy.Reactions.Count, Is.EqualTo(1));
        }

        [Test]
        public void An_entity_without_a_statistic_set_has_no_statistics() {
            var entity = EntityWith(null);

            Assert.That(entity.CollectStatistics(), Is.Empty);
        }
    }
}
