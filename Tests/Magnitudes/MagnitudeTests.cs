using System;
using System.Collections.Generic;
using System.Reflection;
using BBUnity.Entities;
using BBUnity.Identity;
using BBUnity.Tags;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Magnitudes.Tests {

    public class MagnitudeTests {

        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown() {
            foreach (var made in _made) { if (made != null) UnityEngine.Object.DestroyImmediate(made); }
            _made.Clear();
        }

        private static void Set(object target, string field, object value) {
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        }

        private static T Make<T>(params (string Field, object Value)[] fields) where T : Magnitude, new() {
            var magnitude = new T();
            foreach (var (field, value) in fields) Set(magnitude, field, value);
            return magnitude;
        }

        private TagDefinition Tag(string name, TagDefinition parent = null) {
            var tag = ScriptableObject.CreateInstance<TagDefinition>();
            tag.name = name;
            Set(tag, "_parent", parent);
            _made.Add(tag);
            return tag;
        }

        private static EntityModel Entity(TestGame game, string key) {
            return new EntityModel(UniqueId.FromKey("test." + key), null, game.Session.Lifetime, game.Session.Clock,
                game.Session.Identities, game.Root.Tags, game.Root.Events, game.Session.Entities);
        }

        // ---- fixed, range ----

        [Test]
        public void A_static_magnitude_gives_its_amount() {
            Assert.That(Make<FixedMagnitude>(("_amount", 7f)).Resolve((Statistics.StatisticController)null), Is.EqualTo(7));
        }

        [Test]
        public void A_range_stays_inside_its_bounds_including_both_ends() {
            using (TestGame.Create()) {
                var range = new RangeMagnitude(3, 6);
                var seen = new HashSet<int>();
                for (var i = 0; i < 200; i++) seen.Add(range.Resolve((Statistics.StatisticController)null));

                Assert.That(seen, Is.EquivalentTo(new[] { 3, 4, 5, 6 }));
            }
        }

        [Test]
        public void A_range_rolls_the_same_numbers_for_the_same_seed() {
            var first = Rolls(seed: 99UL);
            var second = Rolls(seed: 99UL);
            var other = Rolls(seed: 100UL);

            Assert.That(second, Is.EqualTo(first));
            Assert.That(other, Is.Not.EqualTo(first));
        }

        private static List<int> Rolls(ulong seed) {
            using (TestGame.Create(seed)) {
                var range = new RangeMagnitude(0, 1000);
                var rolls = new List<int>();
                for (var i = 0; i < 10; i++) rolls.Add(range.Resolve((Statistics.StatisticController)null));
                return rolls;
            }
        }

        [Test]
        public void A_range_with_no_session_gives_its_minimum_and_a_flat_range_gives_that_number() {
            Game.Reset();

            Assert.That(new RangeMagnitude(4, 9).Resolve((Statistics.StatisticController)null), Is.EqualTo(4));
            using (TestGame.Create()) {
                Assert.That(new RangeMagnitude(5, 5).Resolve((Statistics.StatisticController)null), Is.EqualTo(5));
            }
        }

        [Test]
        public void A_range_uses_the_combat_stream_so_other_streams_are_not_disturbed() {
            using (var game = TestGame.Create()) {
                var untouched = game.Session.Random.Stream("Loot").State;
                new RangeMagnitude(0, 100).Resolve((Statistics.StatisticController)null);

                Assert.That(game.Session.Random.Stream("Loot").State, Is.EqualTo(untouched));
                Assert.That(game.Session.Random.Stream("Combat").State, Is.Not.EqualTo(untouched));
            }
        }

        // ---- counted sources ----

        [Test]
        public void Per_stack_multiplies_by_the_stack_count_and_is_one_stack_with_no_effect() {
            var perStack = new PerStackMagnitude(3);

            Assert.That(perStack.Resolve(new MagnitudeContext(null, null, 4)), Is.EqualTo(12));
            Assert.That(perStack.Resolve(new MagnitudeContext(null)), Is.EqualTo(3));
            Assert.That(perStack.Resolve(new MagnitudeContext(null, null, 0)), Is.EqualTo(0));
            Assert.That(perStack.Resolve((Statistics.StatisticController)null), Is.EqualTo(3));
        }

        [Test]
        public void Per_tag_count_counts_each_listed_tag_the_entity_carries() {
            var curse = Tag("Curse");
            var bless = Tag("Bless");
            var other = Tag("Other");
            using (var game = TestGame.Create()) {
                var entity = Entity(game, "a");
                var magnitude = new PerTagCountMagnitude(TagSet.Of(curse, bless), 5);
                var source = UniqueId.FromKey("test.source");

                Assert.That(magnitude.Resolve(new MagnitudeContext(null, entity)), Is.EqualTo(0));
                entity.Tags.Add(curse, source);
                entity.Tags.Add(other, source);
                Assert.That(magnitude.Resolve(new MagnitudeContext(null, entity)), Is.EqualTo(5), "an unlisted tag does not count");
                entity.Tags.Add(bless, source);
                Assert.That(magnitude.Resolve(new MagnitudeContext(null, entity)), Is.EqualTo(10));
                entity.Tags.Remove(curse, source);
                Assert.That(magnitude.Resolve(new MagnitudeContext(null, entity)), Is.EqualTo(5), "follows a tag leaving");
            }
        }

        [Test]
        public void Listing_a_parent_counts_every_child_tag_carried() {
            var debuff = Tag("Debuff");
            var poison = Tag("Poison", debuff);
            var slow = Tag("Slow", debuff);
            var haste = Tag("Haste");
            using (var game = TestGame.Create()) {
                var entity = Entity(game, "a");
                var source = UniqueId.FromKey("test.source");
                entity.Tags.Add(poison, source);
                entity.Tags.Add(slow, source);
                entity.Tags.Add(haste, source);

                Assert.That(new PerTagCountMagnitude(TagSet.Of(debuff), 10).Resolve(new MagnitudeContext(null, entity)), Is.EqualTo(20), "two debuffs, not one");
            }
        }

        [Test]
        public void A_tag_covered_by_two_listed_entries_counts_once() {
            var debuff = Tag("Debuff");
            var poison = Tag("Poison", debuff);
            using (var game = TestGame.Create()) {
                var entity = Entity(game, "a");
                entity.Tags.Add(poison, UniqueId.FromKey("test.source"));

                Assert.That(new PerTagCountMagnitude(TagSet.Of(debuff, poison), 10).Resolve(new MagnitudeContext(null, entity)), Is.EqualTo(10));
            }
        }

        [Test]
        public void Per_tag_count_with_no_entity_counts_none() {
            var tag = Tag("Curse");

            Assert.That(new PerTagCountMagnitude(TagSet.Of(tag), 5).Resolve(new MagnitudeContext(null)), Is.EqualTo(0));
        }

        [Test]
        public void The_default_context_resolve_reads_the_attacker_only() {
            var statik = Make<FixedMagnitude>(("_amount", 9f));

            Assert.That(statik.Resolve(new MagnitudeContext(null, null, 5)), Is.EqualTo(9), "stacks do not change a fixed amount");
        }

        // ---- the rename ----

        [Test]
        public void Each_renamed_type_records_its_old_name_for_the_migration() {
            var expected = new Dictionary<Type, string> {
                { typeof(Magnitude), "DamageValue" },
                { typeof(FixedMagnitude), "StaticDamageValue" },
                { typeof(RangeMagnitude), "StaticRangeDamageValue" },
                { typeof(StatisticMagnitude), "StatisticDamageValue" },
                { typeof(StatisticPercentageMagnitude), "StatisticPercentageDamageValue" },
            };

            foreach (var pair in expected) {
                // A type that has moved more than once carries one attribute per former home.
                var moves = (BBUnityMovedFromAttribute[])Attribute.GetCustomAttributes(pair.Key, typeof(BBUnityMovedFromAttribute));
                var moved = Array.Find(moves, move => move.OldName == pair.Value);
                Assert.That(moved, Is.Not.Null, pair.Key.Name);
                Assert.That(moved.OldNamespace, Is.Null, "the namespace did not change");
            }
        }
    }
}
