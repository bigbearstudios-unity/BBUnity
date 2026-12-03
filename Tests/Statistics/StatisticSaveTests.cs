using System.Collections.Generic;
using System.Linq;
using BBUnity.Support.Validation;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Statistics.Tests {

    /// <summary>Saving statistics: current values of resources and the base of statistics that ask for it; everything else is rebuilt.</summary>
    public class StatisticSaveTests : StatisticTestBase {

        private StatisticModifier Flat(float amount) {
            return new StatisticModifier(ModifierOperation.Flat, amount, Source("gear"));
        }

        [Test]
        public void A_resources_current_value_round_trips_to_a_new_model() {
            var health = Resource("Health", 100f);
            using (var game = TestGame.Create()) {
                var before = Model(game, health);
                before.Statistics.Get(health).Damage(35f);
                var save = before.Statistics.Capture();

                var after = Model(game, health);
                var report = after.Statistics.Restore(save);

                Assert.That(after.Statistics.Get(health).Current, Is.EqualTo(65f));
                Assert.That(report.Applied, Is.EqualTo(1));
                Assert.That(report.Unknown, Is.Empty);
            }
        }

        [Test]
        public void The_save_survives_json() {
            var health = Resource("Health", 100f);
            using (var game = TestGame.Create()) {
                var before = Model(game, health);
                before.Statistics.Get(health).Damage(10f);

                var json = JsonUtility.ToJson(before.Statistics.Capture());
                var save = JsonUtility.FromJson<StatisticSaveData>(json);
                var after = Model(game, health);
                after.Statistics.Restore(save);

                Assert.That(after.Statistics.Get(health).Current, Is.EqualTo(90f));
                Assert.That(save.Version, Is.EqualTo(StatisticSaveData.CurrentVersion));
            }
        }

        [Test]
        public void A_value_statistic_is_not_saved_unless_it_asks_for_its_base_to_be() {
            var strength = Value("Strength", 10f);
            using (var game = TestGame.Create()) {
                var model = Model(game, strength);
                model.Statistics.Get(strength).Base = 99f;

                Assert.That(model.Statistics.Capture().Entries, Is.Empty);
            }
        }

        [Test]
        public void A_rebalance_reaches_an_old_save_because_base_values_are_rebuilt() {
            var strength = Value("Strength", 10f);
            var health = Resource("Health", 100f);
            using (var game = TestGame.Create()) {
                var before = Model(game, strength, health);
                before.Statistics.Get(health).Damage(20f);
                var save = before.Statistics.Capture();

                // The designer raises the base value and the maximum after the save was made.
                Set(strength, "_baseValue", 15f);
                Set(health, "_baseMaximum", 200f);
                var after = Model(game, strength, health);
                after.Statistics.Restore(save);

                Assert.That(after.Statistics.Get(strength).Value, Is.EqualTo(15f), "the new base, not the saved one");
                Assert.That(after.Statistics.Get(health).Maximum.Value, Is.EqualTo(200f));
                Assert.That(after.Statistics.Get(health).Current, Is.EqualTo(80f), "the saved current value is kept");
            }
        }

        [Test]
        public void A_saved_current_value_is_held_inside_a_smaller_maximum() {
            var health = Resource("Health", 100f);
            using (var game = TestGame.Create()) {
                var save = Model(game, health).Statistics.Capture();

                Set(health, "_baseMaximum", 60f);
                var after = Model(game, health);
                after.Statistics.Restore(save);

                Assert.That(after.Statistics.Get(health).Current, Is.EqualTo(60f));
            }
        }

        [Test]
        public void A_base_value_marked_persist_base_is_saved_and_restored() {
            var strength = Value("Strength", 10f);
            Set(strength, "_persistBase", true);
            using (var game = TestGame.Create()) {
                var before = Model(game, strength);
                before.Statistics.Get(strength).Base = 25f;
                var save = before.Statistics.Capture();

                var after = Model(game, strength);
                after.Statistics.Restore(save);

                Assert.That(after.Statistics.Get(strength).Base, Is.EqualTo(25f));
            }
        }

        [Test]
        public void Restoring_a_base_does_not_count_a_modifier_that_was_applied_again_twice() {
            var strength = Value("Strength", 10f);
            Set(strength, "_persistBase", true);
            using (var game = TestGame.Create()) {
                var before = Model(game, strength);
                before.Statistics.Get(strength).Base = 20f;
                before.Statistics.AddModifier(StatisticTarget.Of(strength), Flat(5f));
                var save = before.Statistics.Capture();
                Assert.That(save.Entries.Single().Base, Is.EqualTo(20f), "the base is saved, not the final value with the modifier in it");

                var after = Model(game, strength);
                after.Statistics.AddModifier(StatisticTarget.Of(strength), Flat(5f));
                after.Statistics.Restore(save);
                after.Statistics.Restore(save);

                Assert.That(after.Statistics.Get(strength).Value, Is.EqualTo(25f), "20 base plus the one modifier, however often it is restored");
            }
        }

        [Test]
        public void A_current_value_above_the_base_maximum_comes_back_when_restored_after_the_modifier_that_raised_the_maximum() {
            var health = Resource("Health", 100f);
            using (var game = TestGame.Create()) {
                var before = Model(game, health);
                before.Statistics.AddModifier(StatisticTarget.Of(health), Flat(40f));
                before.Statistics.Get(health).Set(140f);
                var save = before.Statistics.Capture();

                var after = Model(game, health);
                after.Statistics.AddModifier(StatisticTarget.Of(health), Flat(40f));
                after.Statistics.Restore(save);

                Assert.That(after.Statistics.Get(health).Current, Is.EqualTo(140f));
            }
        }

        [Test]
        public void A_restored_value_that_meets_a_condition_fires_its_threshold() {
            var poise = Resource("Poise", 100f, new StatisticThresholds(new StatisticThreshold("Staggered", new AtMinimum(), new StatisticThresholdRaiseEvent())));
            using (var game = TestGame.Create()) {
                var before = Model(game, poise);
                before.Statistics.Get(poise).Damage(100f);
                var save = before.Statistics.Capture();

                var after = Model(game, poise);
                var fired = 0;
                after.Statistics.ThresholdReached += reached => fired++;
                after.Statistics.Restore(save);

                Assert.That(fired, Is.EqualTo(1));
            }
        }

        [Test]
        public void A_saved_statistic_the_entity_no_longer_has_is_reported_and_the_rest_still_apply() {
            var health = Resource("Health", 100f);
            var mana = Resource("Mana", 50f);
            using (var game = TestGame.Create()) {
                var before = Model(game, health, mana);
                before.Statistics.Get(health).Damage(10f);
                before.Statistics.Get(mana).Damage(10f);
                var save = before.Statistics.Capture();

                var after = Model(game, health);
                var report = after.Statistics.Restore(save);

                Assert.That(after.Statistics.Get(health).Current, Is.EqualTo(90f));
                Assert.That(report.Unknown.Count, Is.EqualTo(1));
                Assert.That(report.Applied, Is.EqualTo(1));
            }
        }

        [Test]
        public void A_statistic_added_after_the_save_keeps_the_value_the_build_gave_it() {
            var health = Resource("Health", 100f);
            var mana = Resource("Mana", 50f);
            using (var game = TestGame.Create()) {
                var save = Model(game, health).Statistics.Capture();

                var after = Model(game, health, mana);
                after.Statistics.Restore(save);

                Assert.That(after.Statistics.Get(mana).Current, Is.EqualTo(50f));
            }
        }

        [Test]
        public void A_save_from_a_newer_version_is_refused_and_changes_nothing() {
            var health = Resource("Health", 100f);
            using (var game = TestGame.Create()) {
                var model = Model(game, health);
                var save = JsonUtility.FromJson<StatisticSaveData>("{\"_version\":99,\"_entries\":[]}");

                var report = model.Statistics.Restore(save);

                Assert.That(report.Unsupported, Is.True);
                Assert.That(report.Applied, Is.EqualTo(0));
            }
        }

        [Test]
        public void Persist_base_on_a_derived_statistic_is_a_warning() {
            var strength = Value("Strength", 10f);
            var attack = Value("Attack", 0f, new Derived(new WeightedSumFormula()));
            Set(attack, "_persistBase", true);

            var issues = ((IValidatable)attack).Validate();

            Assert.That(issues.Exists(issue => issue.Severity == ValidationSeverity.Warning && issue.Message.Contains("derived")), Is.True);
        }
    }
}
