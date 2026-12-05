using System;
using System.Collections.Generic;
using BBUnity.Identity;
using BBUnity.Magnitudes;
using BBUnity.Support.Validation;
using BBUnity.TestSupport;
using NUnit.Framework;

namespace BBUnity.Statistics.Tests {

    public class StatisticBehaviourTests : StatisticTestBase {

        [Serializable]
        private sealed class Throwing : StatisticThresholdReaction {
            protected override StatisticThresholdReactionInstance Create(ResourceStatistic resource) { return new Instance(); }

            private sealed class Instance : StatisticThresholdReactionInstance {
                public override void Reached(in StatisticThresholdContext context) { throw new InvalidOperationException("reaction broke"); }
            }
        }

        // ---- the float form of a magnitude ----

        [Test]
        public void A_magnitude_can_resolve_to_a_fraction_while_its_whole_number_form_rounds() {
            var perStack = new PerStackMagnitude(2.5f);
            var context = new MagnitudeContext(null, null, 3);

            Assert.That(perStack.ResolveFloat(context), Is.EqualTo(7.5f));
            Assert.That(new PerStackMagnitude(12.4f).Resolve(new MagnitudeContext(null, null, 1)), Is.EqualTo(12));
        }

        [Test]
        public void A_percent_modifier_driven_by_stacks_can_be_a_fraction_of_a_point() {
            var strength = Value("Strength", 10f);
            using (var game = TestGame.Create()) {
                var model = Model(game, strength);
                model.Statistics.AddModifier(StatisticTarget.Of(strength), StatisticModifier.FromMagnitude(ModifierOperation.Percent, new PerStackMagnitude(12.5f), Source("curse"), 1));

                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(11.25f).Within(1e-4f));

                model.Statistics.SetStacks(Source("curse"), 2);
                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(12.5f).Within(1e-4f));
            }
        }

        // ---- regeneration ----

        [Test]
        public void Regeneration_adds_its_amount_each_interval_of_game_time() {
            var mana = Resource("Mana", 100f, new Regenerating(new RegenerationEffector(5f, 1f)));
            using (var game = TestGame.Create()) {
                var model = Model(game, mana);
                var resource = model.Statistics.Get(mana);
                resource.Damage(50f);

                game.Advance(3.05f);

                Assert.That(resource.Current, Is.EqualTo(65f), "three intervals of five");
            }
        }

        [Test]
        public void Regeneration_waits_for_its_delay_after_damage_and_damage_starts_the_wait_again() {
            var health = Resource("Health", 100f, new Regenerating(new RegenerationEffector(5f, 1f, 2f)));
            using (var game = TestGame.Create()) {
                var model = Model(game, health);
                var resource = model.Statistics.Get(health);
                resource.Damage(50f);

                game.Advance(1.9f);
                Assert.That(resource.Current, Is.EqualTo(50f), "still inside the delay");

                game.Advance(1.5f);
                Assert.That(resource.Current, Is.EqualTo(55f), "one interval after the delay ended");

                resource.Damage(10f);
                game.Advance(1.5f);
                Assert.That(resource.Current, Is.EqualTo(45f), "hit again, so it waits again");
            }
        }

        [Test]
        public void A_negative_amount_drains_and_stops_at_the_minimum() {
            var poison = Resource("Health", 10f, new Regenerating(new RegenerationEffector(-4f, 1f)));
            using (var game = TestGame.Create()) {
                var model = Model(game, poison);
                var resource = model.Statistics.Get(poison);

                game.Advance(5.05f);

                Assert.That(resource.Current, Is.EqualTo(0f));
                Assert.That(resource.IsAtMinimum, Is.True);
            }
        }

        [Test]
        public void An_effectors_own_changes_are_not_a_reduction_that_restarts_the_delay() {
            var shield = Resource("Shield", 100f, new Regenerating(new RegenerationEffector(-1f, 1f), new RegenerationEffector(10f, 1f, 5f)));
            using (var game = TestGame.Create()) {
                var model = Model(game, shield);
                var resource = model.Statistics.Get(shield);

                game.Advance(3.05f);

                Assert.That(resource.SecondsSinceReduction, Is.EqualTo(float.PositiveInfinity), "a drain is not damage");
            }
        }

        [Test]
        public void A_delayed_refill_waits_for_a_quiet_moment_then_fills_at_once_or_at_a_rate() {
            var instant = Resource("Shield", 100f, new Regenerating(new DelayedRefillEffector(2f)));
            var rated = Resource("Barrier", 100f, new Regenerating(new DelayedRefillEffector(2f, 10f)));
            using (var game = TestGame.Create()) {
                var model = Model(game, instant, rated);
                var shield = model.Statistics.Get(instant);
                var barrier = model.Statistics.Get(rated);
                shield.Damage(80f);
                barrier.Damage(80f);

                game.Advance(1.5f);
                Assert.That(shield.Current, Is.EqualTo(20f));

                game.Advance(1f);
                Assert.That(shield.Current, Is.EqualTo(100f), "all at once after the quiet moment");
                Assert.That(barrier.Current, Is.EqualTo(25f).Within(1f), "ten a second for the half second after it began");
            }
        }

        [Test]
        public void Regeneration_follows_the_entitys_own_time_scale_and_stops_while_it_is_stopped() {
            var mana = Resource("Mana", 100f, new Regenerating(new RegenerationEffector(10f, 1f)));
            using (var game = TestGame.Create()) {
                var model = Model(game, mana);
                var resource = model.Statistics.Get(mana);
                resource.Damage(90f);

                model.TimeScales.Push(Source("slow"), 0.5f);
                game.Advance(2.05f);
                Assert.That(resource.Current, Is.EqualTo(20f), "half speed: one interval in two seconds");

                model.TimeScales.Push(Source("stop"), 0f);
                game.Advance(3f);
                Assert.That(resource.Current, Is.EqualTo(20f), "a stopped entity regenerates nothing");
            }
        }

        [Test]
        public void Only_statistics_that_need_time_tick_and_the_rest_cost_nothing() {
            var strength = Value("Strength");
            var mana = Resource("Mana", 100f, new Regenerating(new RegenerationEffector(1f, 1f)));
            using (var game = TestGame.Create()) {
                // The session\'s own services tick in this phase too.
                var idle = game.Session.Ticks.ActiveCount(TickPhase.Late);
                var plain = Model(game, strength);
                Assert.That(plain.Statistics.NeedsTick, Is.False);
                Assert.That(game.Session.Ticks.ActiveCount(TickPhase.Late), Is.EqualTo(idle));

                var regenerating = Model(game, mana);
                Assert.That(regenerating.Statistics.NeedsTick, Is.True);
                Assert.That(game.Session.Ticks.ActiveCount(TickPhase.Late), Is.EqualTo(idle + 1));
            }
        }

        [Test]
        public void A_timed_modifier_wakes_the_tick_and_lets_it_sleep_again_when_it_expires() {
            var strength = Value("Strength", 10f);
            using (var game = TestGame.Create()) {
                // The session\'s own services tick in this phase too.
                var idle = game.Session.Ticks.ActiveCount(TickPhase.Late);
                var model = Model(game, strength);
                Assert.That(game.Session.Ticks.ActiveCount(TickPhase.Late), Is.EqualTo(idle));

                model.Statistics.AddModifier(StatisticTarget.Of(strength), new StatisticModifier(ModifierOperation.Flat, 5f, Source("potion"), 1f));
                Assert.That(game.Session.Ticks.ActiveCount(TickPhase.Late), Is.EqualTo(idle + 1));
                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(15f));

                game.Advance(1.2f);
                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(10f));
                Assert.That(game.Session.Ticks.ActiveCount(TickPhase.Late), Is.EqualTo(idle));
            }
        }

        [Test]
        public void A_timed_modifier_added_straight_to_a_statistic_also_wakes_the_tick() {
            var strength = Value("Strength", 10f);
            using (var game = TestGame.Create()) {
                // The session\'s own services tick in this phase too.
                var idle = game.Session.Ticks.ActiveCount(TickPhase.Late);
                var model = Model(game, strength);

                model.Statistics.Get(strength).AddModifier(new StatisticModifier(ModifierOperation.Flat, 5f, Source("potion"), 1f));

                Assert.That(game.Session.Ticks.ActiveCount(TickPhase.Late), Is.EqualTo(idle + 1));
            }
        }

        [Test]
        public void An_idle_tick_allocates_nothing() {
            var mana = Resource("Mana", 100f, new Regenerating(new RegenerationEffector(1f, 1f)),
                new StatisticThresholds(new StatisticThreshold("Flinched", new AccumulatedChange(50f, 2f))));
            using (var game = TestGame.Create()) {
                Model(game, mana);
                var ticks = game.Session.Ticks;

                AllocationAssert.AssertNoAllocations(() => ticks.RunFixedTick());
            }
        }

        [Test]
        public void Regenerating_belongs_on_a_resource_and_warns_when_empty() {
            var onValue = Value("Strength", 10f, new Regenerating(new RegenerationEffector()));
            var empty = Resource("Mana", 100f, new Regenerating());
            var issues = new List<ValidationIssue>();

            onValue.Validate(issues);
            empty.Validate(issues);

            Assert.That(issues.Exists(i => i.Severity == ValidationSeverity.Error && i.Message.Contains("'Regenerating' is for a resource")), Is.True);
            Assert.That(issues.Exists(i => i.Message.Contains("has no effectors")), Is.True);
        }

        // ---- thresholds ----

        [Test]
        public void A_threshold_grants_a_tag_while_its_condition_holds_and_takes_it_back_after() {
            var poise = Resource("Poise", 50f, new StatisticThresholds(new StatisticThreshold("Staggered", new AtMinimum(), new StatisticThresholdGrantTag(Tag("Staggered")))));
            var staggered = ((StatisticThresholds)poise.Get<StatisticThresholds>()).Items[0].Reactions[0] as StatisticThresholdGrantTag;
            using (var game = TestGame.Create()) {
                var model = Model(game, poise);
                var resource = model.Statistics.Get(poise);
                Assert.That(model.Tags.Has(staggered.Tag), Is.False);

                resource.Damage(50f);
                Assert.That(model.Tags.Has(staggered.Tag), Is.True, "at its minimum");

                resource.Restore(10f);
                Assert.That(model.Tags.Has(staggered.Tag), Is.False, "refilled");
            }
        }

        [Test]
        public void A_condition_that_already_holds_when_the_entity_is_built_fires_then() {
            var full = Tag("Full");
            var health = Resource("Health", 100f, new StatisticThresholds(new StatisticThreshold("Full", new AtMaximum(), new StatisticThresholdGrantTag(full))));
            using (var game = TestGame.Create()) {
                var model = Model(game, health);

                Assert.That(model.Tags.Has(full), Is.True);
                model.Statistics.Get(health).Damage(1f);
                Assert.That(model.Tags.Has(full), Is.False);
            }
        }

        [Test]
        public void Below_a_fraction_holds_until_the_resource_climbs_back() {
            var hurt = Tag("Hurt");
            var health = Resource("Health", 100f, new StatisticThresholds(new StatisticThreshold("Hurt", new BelowFraction(0.25f), new StatisticThresholdGrantTag(hurt))));
            using (var game = TestGame.Create()) {
                var model = Model(game, health);
                var resource = model.Statistics.Get(health);

                resource.Damage(70f);
                Assert.That(model.Tags.Has(hurt), Is.False, "30% is not below a quarter");
                resource.Damage(10f);
                Assert.That(model.Tags.Has(hurt), Is.True);
                resource.Restore(10f);
                Assert.That(model.Tags.Has(hurt), Is.False);
            }
        }

        [Test]
        public void A_threshold_follows_a_change_of_the_maximum_that_moves_the_fraction() {
            var hurt = Tag("Hurt");
            var health = Resource("Health", 100f, new StatisticThresholds(new StatisticThreshold("Hurt", new BelowFraction(0.5f), new StatisticThresholdGrantTag(hurt))));
            using (var game = TestGame.Create()) {
                var model = Model(game, health);
                var resource = model.Statistics.Get(health);
                resource.Damage(40f);
                Assert.That(model.Tags.Has(hurt), Is.False, "60 of 100");

                model.Statistics.AddModifier(StatisticTarget.Of(health), new StatisticModifier(ModifierOperation.Flat, 100f, Source("buff")));
                Assert.That(model.Tags.Has(hurt), Is.True, "60 of 200 is under half");
            }
        }

        [Test]
        public void Raise_event_publishes_on_the_bus_with_the_threshold_name_and_the_cause_of_the_change() {
            var poise = Resource("Poise", 50f, new StatisticThresholds(new StatisticThreshold("Staggered", new AtMinimum(), new StatisticThresholdRaiseEvent(true))));
            var cause = new object();
            using (var game = TestGame.Create()) {
                var reached = new List<StatisticThresholdReached>();
                var left = new List<StatisticThresholdLeft>();
                game.Root.Events.Subscribe<StatisticThresholdReached>(game.Root.Lifetime, reached.Add);
                game.Root.Events.Subscribe<StatisticThresholdLeft>(game.Root.Lifetime, left.Add);
                var model = Model(game, poise);
                var resource = model.Statistics.Get(poise);

                resource.Damage(50f, Source("sword"), cause);
                resource.Restore(5f);

                Assert.That(reached.Count, Is.EqualTo(1));
                Assert.That(reached[0].Threshold, Is.EqualTo("Staggered"));
                Assert.That(reached[0].Statistic, Is.SameAs(poise));
                Assert.That(reached[0].Entity, Is.EqualTo(model.Id));
                Assert.That(reached[0].Change.Cause, Is.SameAs(cause), "killer credit can read it");
                Assert.That(reached[0].Change.Source, Is.EqualTo(Source("sword")));
                Assert.That(left.Count, Is.EqualTo(1));
            }
        }

        [Test]
        public void Every_firing_threshold_raises_the_local_event_but_only_raise_event_uses_the_bus() {
            var poise = Resource("Poise", 50f, new StatisticThresholds(new StatisticThreshold("Quiet", new AtMinimum())));
            using (var game = TestGame.Create()) {
                var busCount = 0;
                game.Root.Events.Subscribe<StatisticThresholdReached>(game.Root.Lifetime, e => busCount++);
                var model = Model(game, poise);
                var local = new List<string>();
                model.Statistics.ThresholdReached += e => local.Add(e.Threshold);

                model.Statistics.Get(poise).Damage(50f);

                Assert.That(local, Is.EqualTo(new[] { "Quiet" }));
                Assert.That(busCount, Is.EqualTo(0));
            }
        }

        [Test]
        public void Accumulated_change_fires_when_the_total_is_reached_within_the_window_and_starts_again() {
            var poise = Resource("Poise", 1000f, new StatisticThresholds(new StatisticThreshold("Flinched", new AccumulatedChange(100f, 2f))));
            using (var game = TestGame.Create()) {
                var model = Model(game, poise);
                var resource = model.Statistics.Get(poise);
                var fired = 0;
                model.Statistics.ThresholdReached += e => fired++;

                resource.Damage(60f);
                resource.Damage(50f);
                Assert.That(fired, Is.EqualTo(1));

                resource.Damage(60f);
                Assert.That(fired, Is.EqualTo(1), "it started again from nothing");
            }
        }

        [Test]
        public void Accumulated_change_forgets_what_it_gathered_when_the_window_closes() {
            var poise = Resource("Poise", 1000f, new StatisticThresholds(new StatisticThreshold("Flinched", new AccumulatedChange(100f, 2f))));
            using (var game = TestGame.Create()) {
                var model = Model(game, poise);
                var resource = model.Statistics.Get(poise);
                var fired = 0;
                model.Statistics.ThresholdReached += e => fired++;

                resource.Damage(60f);
                game.Advance(2.2f);
                resource.Damage(60f);

                Assert.That(fired, Is.EqualTo(0));
            }
        }

        [Test]
        public void A_sliding_window_counts_changes_that_straddle_where_a_fixed_one_would_have_closed() {
            // 20 at 0s, 60 at 1.5s, 60 at 2.1s: the fixed window closes at 2s and forgets; the sliding one still holds the 1.5s and 2.1s hits.
            foreach (var window in new[] { AccumulationWindow.Fixed, AccumulationWindow.Sliding }) {
                var poise = Resource("Poise", 1000f, new StatisticThresholds(new StatisticThreshold("Flinched",
                    new AccumulatedChange(100f, 2f, StatisticChangeKinds.Damage, window))));
                using (var game = TestGame.Create()) {
                    var model = Model(game, poise);
                    var resource = model.Statistics.Get(poise);
                    var fired = 0;
                    model.Statistics.ThresholdReached += e => fired++;

                    resource.Damage(20f);
                    game.Advance(1.5f);
                    resource.Damage(60f);
                    game.Advance(0.6f);
                    resource.Damage(60f);

                    Assert.That(fired, Is.EqualTo(window == AccumulationWindow.Sliding ? 1 : 0), window.ToString());
                }
            }
        }

        [Test]
        public void A_sliding_window_forgets_each_change_on_its_own_and_starts_again_after_firing() {
            var poise = Resource("Poise", 1000f, new StatisticThresholds(new StatisticThreshold("Flinched",
                new AccumulatedChange(100f, 2f, StatisticChangeKinds.Damage, AccumulationWindow.Sliding))));
            using (var game = TestGame.Create()) {
                var model = Model(game, poise);
                var resource = model.Statistics.Get(poise);
                var fired = 0;
                model.Statistics.ThresholdReached += e => fired++;

                resource.Damage(60f);
                game.Advance(2.5f);
                resource.Damage(60f);
                Assert.That(fired, Is.EqualTo(0), "the first 60 has expired");

                resource.Damage(60f);
                Assert.That(fired, Is.EqualTo(1));
                resource.Damage(60f);
                Assert.That(fired, Is.EqualTo(1), "it started again from nothing");
            }
        }

        [Test]
        public void Accumulated_change_counts_only_the_chosen_kinds_and_the_consumer_can_reset_it() {
            var poise = Resource("Poise", 1000f, new StatisticThresholds(new StatisticThreshold("Flinched", new AccumulatedChange(100f, 0f))));
            using (var game = TestGame.Create()) {
                var model = Model(game, poise);
                var resource = model.Statistics.Get(poise);
                var fired = 0;
                model.Statistics.ThresholdReached += e => fired++;

                resource.Change(-80f, StatisticChangeKind.Spend);
                resource.Change(-80f, StatisticChangeKind.Effect);
                resource.Restore(300f);
                Assert.That(fired, Is.EqualTo(0), "spending, effects and healing are not damage");

                resource.Damage(60f);
                model.Statistics.ResetThresholds(poise);
                resource.Damage(60f);
                Assert.That(fired, Is.EqualTo(0), "reset forgot the first 60");

                resource.Damage(60f);
                Assert.That(fired, Is.EqualTo(1));
            }
        }

        [Test]
        public void A_reaction_that_throws_is_reported_and_the_others_still_run() {
            var marked = Tag("Marked");
            var poise = Resource("Poise", 50f, new StatisticThresholds(new StatisticThreshold("Staggered", new AtMinimum(), new Throwing(), new StatisticThresholdGrantTag(marked))));
            using (var game = TestGame.Create()) {
                var model = Model(game, poise);

                model.Statistics.Get(poise).Damage(50f);

                Assert.That(model.Tags.Has(marked), Is.True);
                Assert.That(game.Failures.Exists(m => m.Contains("reaction broke")), Is.True);
            }
        }

        [Test]
        public void The_die_stub_and_an_apply_reaction_with_no_effect_do_nothing_and_validation_says_so() {
            var poise = Resource("Poise", 50f, new StatisticThresholds(new StatisticThreshold("Dead", new AtMinimum(), new StatisticThresholdDie(), new StatisticThresholdApplyStatusEffect())));
            using (var game = TestGame.Create()) {
                var model = Model(game, poise);
                Assert.DoesNotThrow(() => model.Statistics.Get(poise).Damage(50f));
            }

            var issues = new List<ValidationIssue>();
            poise.Validate(issues);
            Assert.That(issues.Exists(i => i.Message.Contains("'Die' does nothing")), Is.True);
            Assert.That(issues.Exists(i => i.Message.Contains("'Apply Status Effect' has no status effect")), Is.True);
        }

        [Test]
        public void Thresholds_validate_a_missing_condition_a_missing_tag_and_a_value_statistic() {
            var poise = Resource("Poise", 50f, new StatisticThresholds(
                new StatisticThreshold("NoCondition", null, new StatisticThresholdRaiseEvent()),
                new StatisticThreshold("NoTag", new AtMinimum(), new StatisticThresholdGrantTag()),
                new StatisticThreshold("NoReactions", new AtMinimum())));
            var onValue = Value("Strength", 10f, new StatisticThresholds(new StatisticThreshold("X", new AtMinimum(), new StatisticThresholdRaiseEvent())));
            var issues = new List<ValidationIssue>();

            poise.Validate(issues);
            onValue.Validate(issues);

            Assert.That(issues.Exists(i => i.Message.Contains("'NoCondition' on 'Poise' has no condition")), Is.True);
            Assert.That(issues.Exists(i => i.Message.Contains("'Grant Tag' has no tag")), Is.True);
            Assert.That(issues.Exists(i => i.Message.Contains("'NoReactions' on 'Poise' does nothing")), Is.True);
            Assert.That(issues.Exists(i => i.Severity == ValidationSeverity.Error && i.Message.Contains("'StatisticThresholds' is for a resource")), Is.True);
        }
    }
}
