using System;
using System.Collections.Generic;
using System.Linq;
using BBUnity.Support.Validation;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Statistics.Tests {

    /// <summary>The data and instance split of thresholds: one shared condition and reaction, a separate instance for each resource.</summary>
    public class ThresholdInstanceTests : StatisticTestBase {

        // An example of a reaction written the way Documentation/Extending.md describes: data, and an instance that does the work.
        [Serializable]
        public sealed class RefillReaction : StatisticThresholdReaction {

            [SerializeField] private float _amount = 50f;

            public RefillReaction() { }

            public RefillReaction(float amount) { _amount = amount; }

            protected override StatisticThresholdReactionInstance Create(ResourceStatistic resource) { return new Instance(_amount); }

            private sealed class Instance : StatisticThresholdReactionInstance {

                private readonly float _amount;

                public Instance(float amount) { _amount = amount; }

                public override void Reached(in StatisticThresholdContext context) {
                    context.Resource.Change(_amount, StatisticChangeKind.Effect);
                }
            }
        }

        [Test]
        public void Two_entities_sharing_one_threshold_keep_their_own_totals() {
            var poise = Resource("Poise", 100f, new StatisticThresholds(new StatisticThreshold("Flinched", new AccumulatedChange(100f, 0f), new StatisticThresholdRaiseEvent())));
            using (var game = TestGame.Create()) {
                var first = Model(game, poise);
                var second = Model(game, poise);
                var firstFlinches = 0;
                var secondFlinches = 0;
                first.Statistics.ThresholdReached += e => firstFlinches++;
                second.Statistics.ThresholdReached += e => secondFlinches++;

                first.Statistics.Get(poise).Damage(60f);
                second.Statistics.Get(poise).Damage(60f);
                Assert.That(firstFlinches + secondFlinches, Is.EqualTo(0), "60 and 60 do not add up across entities");

                first.Statistics.Get(poise).Damage(60f);

                Assert.That(firstFlinches, Is.EqualTo(1));
                Assert.That(secondFlinches, Is.EqualTo(0));
            }
        }

        [Test]
        public void A_level_condition_instance_remembers_whether_it_held_so_it_fires_once_each_way() {
            using (var game = TestGame.Create()) {
                var health = Resource("Health", 100f);
                var model = Model(game, health);
                var resource = model.Statistics.Get(health);
                var instance = new BelowFraction(0.5f).CreateInstance(resource);

                Assert.That(instance.Evaluate(default, false, 0f), Is.EqualTo(StatisticThresholdSignal.None));
                resource.Damage(60f);
                Assert.That(instance.Evaluate(default, false, 0f), Is.EqualTo(StatisticThresholdSignal.Reached));
                Assert.That(instance.Evaluate(default, false, 0f), Is.EqualTo(StatisticThresholdSignal.None), "already held");
                resource.Change(60f, StatisticChangeKind.Restore);
                Assert.That(instance.Evaluate(default, false, 0f), Is.EqualTo(StatisticThresholdSignal.Left));
            }
        }

        [Test]
        public void An_example_reaction_does_its_work_through_its_instance() {
            var mana = Resource("Mana", 100f, new StatisticThresholds(new StatisticThreshold("Low", new BelowFraction(0.1f), new RefillReaction(50f))));
            using (var game = TestGame.Create()) {
                var model = Model(game, mana);
                var resource = model.Statistics.Get(mana);

                resource.Damage(95f);

                Assert.That(resource.Current, Is.EqualTo(55f), "5 left, refilled by 50");
            }
        }

        [Test]
        public void Conditions_and_reactions_get_ids_when_their_trait_is_added() {
            var condition = new AtMinimum();
            var reaction = new StatisticThresholdRaiseEvent();
            var poise = Resource("Poise", 100f, new StatisticThresholds(new StatisticThreshold("Staggered", condition, reaction)));

            Assert.That(condition.Id.IsValid, Is.True);
            Assert.That(reaction.Id.IsValid, Is.True);
            Assert.That(condition.Id, Is.Not.EqualTo(reaction.Id));
            Assert.That(((IValidatable)poise).Validate(), Is.Empty);
        }

        [Test]
        public void A_condition_with_a_bad_setting_reports_it_through_the_definition() {
            var poise = Resource("Poise", 100f, new StatisticThresholds(new StatisticThreshold("Flinched", new AccumulatedChange(0f, 2f), new StatisticThresholdRaiseEvent())));

            var issue = ((IValidatable)poise).Validate().Single();

            Assert.That(issue.Severity, Is.EqualTo(ValidationSeverity.Warning));
            Assert.That(issue.Message, Does.Contain("amount"));
        }
    }
}
