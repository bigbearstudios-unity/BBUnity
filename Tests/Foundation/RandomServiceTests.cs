using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace BBUnity.Tests {
    public class RandomServiceTests {

        // The golden values are the replay and saved-state contract: never edit them to make a test pass.

        [Test]
        public void Generator_matches_the_published_SplitMix64_sequence() {
            var generator = new RandomGenerator(0);
            Assert.That(generator.NextULong(), Is.EqualTo(0xE220A8397B1DCDAFUL));
            Assert.That(generator.NextULong(), Is.EqualTo(0x6E789E6AA1B965F4UL));
            Assert.That(generator.NextULong(), Is.EqualTo(0x06C45D188009454FUL));
        }

        [Test]
        public void Generator_continues_from_a_saved_state() {
            var a = new RandomGenerator(99);
            a.NextULong();
            a.NextULong();
            var b = new RandomGenerator(a.State);
            for (var i = 0; i < 5; i++) Assert.That(b.NextULong(), Is.EqualTo(a.NextULong()));
        }

        [Test]
        public void Generator_values_stay_in_range() {
            var generator = new RandomGenerator(5);
            for (var i = 0; i < 2000; i++) {
                var f = generator.NextFloat();
                Assert.That(f, Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
                Assert.That(generator.NextInt(7), Is.InRange(0, 6));
                Assert.That(generator.Range(-3, 4), Is.InRange(-3, 3));
                Assert.That(generator.Range(2f, 3f), Is.GreaterThanOrEqualTo(2f).And.LessThan(3f));
            }
        }

        [Test]
        public void Generator_covers_every_value_of_a_small_range() {
            var generator = new RandomGenerator(11);
            var seen = new HashSet<int>();
            for (var i = 0; i < 500; i++) seen.Add(generator.NextInt(6));
            Assert.That(seen.Count, Is.EqualTo(6));
        }

        [Test]
        public void Chance_of_zero_never_happens_and_one_always_does() {
            var generator = new RandomGenerator(3);
            for (var i = 0; i < 200; i++) {
                Assert.That(generator.Chance(0f), Is.False);
                Assert.That(generator.Chance(1f), Is.True);
            }
        }

        [Test]
        public void Bad_ranges_are_rejected() {
            var generator = new RandomGenerator(1);
            Assert.Throws<ArgumentOutOfRangeException>(() => generator.NextInt(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => generator.Range(5, 5));
        }

        [Test]
        public void Keyed_rolls_match_the_golden_values() {
            var service = new RandomService(42);
            Assert.That(service.Roll(7, 0), Is.EqualTo(0x17C2EAFC36016B99UL));
            Assert.That(service.Roll(7, 1), Is.EqualTo(0x8AC751700480C5D7UL));
            Assert.That(service.Roll(7, 2), Is.EqualTo(0x9F410A85EE9928C0UL));
            Assert.That(service.Roll(8, 0), Is.EqualTo(0xFA61F1DB2DCD531FUL));
        }

        [Test]
        public void A_keyed_roll_is_independent_of_call_order_and_of_other_rolls() {
            var first = new RandomService(42);
            var a1 = first.Roll(7, 0);
            var b1 = first.Roll(8, 0);
            first.Stream("Combat").NextULong();

            var second = new RandomService(42);
            second.Cosmetic.NextULong();
            var b2 = second.Roll(8, 0);
            var a2 = second.Roll(7, 0);

            Assert.That(a2, Is.EqualTo(a1));
            Assert.That(b2, Is.EqualTo(b1));
        }

        [Test]
        public void Keyed_rolls_depend_on_the_world_seed_the_key_and_the_index() {
            var service = new RandomService(42);
            Assert.That(new RandomService(43).Roll(7, 0), Is.Not.EqualTo(service.Roll(7, 0)));
            Assert.That(service.Roll(8, 0), Is.Not.EqualTo(service.Roll(7, 0)));
            Assert.That(service.Roll(7, 1), Is.Not.EqualTo(service.Roll(7, 0)));
        }

        [Test]
        public void Keyed_helpers_use_the_same_roll_and_stay_in_range() {
            var service = new RandomService(42);
            for (var i = 0; i < 200; i++) {
                Assert.That(service.RollFloat(3, i), Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
                Assert.That(service.RollInt(3, i, 5), Is.InRange(0, 4));
            }
            Assert.That(service.RollInt(3, 4, 1000), Is.EqualTo(service.RollInt(3, 4, 1000)));
        }

        [Test]
        public void A_keyed_generator_has_a_fixed_sequence_for_the_key() {
            var generator = new RandomService(42).For(7);
            Assert.That(generator.NextULong(), Is.EqualTo(0x76C4E811CB1F549AUL));
            Assert.That(generator.NextULong(), Is.EqualTo(0x14F8F7DACCA1D549UL));
        }

        [Test]
        public void Streams_match_the_golden_values_and_are_created_once() {
            var service = new RandomService(42, 1);
            var combat = service.Stream("Combat");
            Assert.That(service.Stream("Combat"), Is.SameAs(combat));
            Assert.That(combat.NextULong(), Is.EqualTo(0x5BDCCB18383CF074UL));
            Assert.That(combat.NextULong(), Is.EqualTo(0x1CF0A2A50DDEB244UL));
        }

        [Test]
        public void Streams_are_independent_of_each_other() {
            var alone = new RandomService(42, 1);
            var expected = alone.Stream("AI").NextULong();

            var busy = new RandomService(42, 1);
            for (var i = 0; i < 10; i++) busy.Stream("Combat").NextULong();
            Assert.That(busy.Stream("AI").NextULong(), Is.EqualTo(expected));
        }

        [Test]
        public void A_different_session_counter_gives_different_streams() {
            var a = new RandomService(42, 1).Stream("Combat").NextULong();
            var b = new RandomService(42, 2).Stream("Combat").NextULong();
            Assert.That(b, Is.Not.EqualTo(a));
        }

        [Test]
        public void A_stream_continues_correctly_after_its_state_is_saved_and_loaded() {
            var service = new RandomService(42, 1);
            service.Stream("Combat").NextULong();
            service.Stream("AI").NextULong();
            service.Stream("AI").NextULong();
            var saved = service.SaveStreams();
            var expectedCombat = new[] { service.Stream("Combat").NextULong(), service.Stream("Combat").NextULong() };
            var expectedAi = service.Stream("AI").NextULong();

            var restored = new RandomService(42, 1);
            restored.LoadStreams(saved);

            Assert.That(restored.Stream("Combat").NextULong(), Is.EqualTo(expectedCombat[0]));
            Assert.That(restored.Stream("Combat").NextULong(), Is.EqualTo(expectedCombat[1]));
            Assert.That(restored.Stream("AI").NextULong(), Is.EqualTo(expectedAi));
        }

        [Test]
        public void Saved_streams_are_ordered_by_name_and_leave_out_the_cosmetic_stream() {
            var service = new RandomService(42, 1);
            service.Stream("Combat");
            service.Stream("AI");
            service.Cosmetic.NextULong();
            var saved = service.SaveStreams();
            Assert.That(Array.ConvertAll(saved, s => s.Name), Is.EqualTo(new[] { "AI", "Combat" }));
        }

        [Test]
        public void Saved_state_survives_a_json_round_trip() {
            var service = new RandomService(42, 1);
            service.Stream("Combat").NextULong();
            var wrapper = new StateList { Streams = service.SaveStreams() };
            var back = UnityEngine.JsonUtility.FromJson<StateList>(UnityEngine.JsonUtility.ToJson(wrapper));
            Assert.That(back.Streams[0].State, Is.EqualTo(wrapper.Streams[0].State));
            Assert.That(back.Streams[0].Name, Is.EqualTo("Combat"));
        }

        [Serializable]
        private class StateList {
            public RandomStreamState[] Streams;
        }

        [Test]
        public void The_cosmetic_stream_is_seedable_for_tests_and_is_not_tied_to_the_world_seed() {
            var a = new RandomService(42, 0, 5);
            var b = new RandomService(99, 0, 5);
            Assert.That(a.Cosmetic.NextULong(), Is.EqualTo(b.Cosmetic.NextULong()));
        }

        [Test]
        public void Rolls_and_stream_draws_allocate_nothing() {
            var service = new RandomService(42, 1);
            var combat = service.Stream("Combat");
            BBUnity.TestSupport.AllocationAssert.AssertNoAllocations(() => {
                service.Roll(7, 1);
                service.RollInt(7, 2, 10);
                var generator = service.For(9);
                generator.NextFloat();
                combat.Chance(0.5f);
                combat.Range(1, 6);
            });
        }

        [Test]
        public void An_unnamed_stream_is_rejected() {
            Assert.Throws<ArgumentException>(() => new RandomService(1).Stream(""));
        }
    }
}
