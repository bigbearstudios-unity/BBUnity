using System.Collections.Generic;
using System.Reflection;
using BBUnity.Conditions;
using BBUnity.Entities;
using BBUnity.Entities.Building;
using BBUnity.Events;
using BBUnity.Identity;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Tags.Tests {

    public class TagTests {

        private readonly List<Object> _made = new List<Object>();
        private TagRegistry _registry;
        private EventBus _bus;
        private Lifetime _life;

        [SetUp]
        public void SetUp() {
            _registry = new TagRegistry();
            _bus = new EventBus();
            _life = Lifetime.CreateRoot(LifetimeKind.Level);
        }

        [TearDown]
        public void TearDown() {
            foreach (var made in _made) { if (made != null) Object.DestroyImmediate(made); }
            _made.Clear();
            _life.End();
        }

        private TagDefinition Tag(string name, TagDefinition parent = null, bool bus = false) {
            var tag = ScriptableObject.CreateInstance<TagDefinition>();
            tag.name = name;
            Set(tag, "_parent", parent);
            Set(tag, "_publishOnBus", bus);
            Set(tag, "_uniqueId", UniqueId.FromKey("test." + name));
            _made.Add(tag);
            return tag;
        }

        private static void Set(object target, string field, object value) {
            // Reflection does not return a base class's private fields from a derived type, so walk up.
            FieldInfo info = null;
            for (var type = target.GetType(); info == null && type != null; type = type.BaseType)
                info = type.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            info.SetValue(target, value);
        }

        private TagState State(UniqueId? owner = null) {
            return new TagState(_registry, owner ?? UniqueId.FromKey("test.entity"), _bus);
        }

        private static UniqueId Source(string key) { return UniqueId.FromKey("test.source." + key); }

        // ---- query over a list ----

        [Test]
        public void A_query_matches_all_any_and_none_over_a_list() {
            var fire = Tag("Fire");
            var ice = Tag("Ice");
            var heavy = Tag("Heavy");
            var tags = new List<TagDefinition> { fire, heavy };

            Assert.That(new TagQuery().Matches(tags), Is.True, "an empty query matches everything");
            Assert.That(TagQuery.MustHave(fire, heavy).Matches(tags), Is.True);
            Assert.That(TagQuery.MustHave(fire, ice).Matches(tags), Is.False);
            Assert.That(new TagQuery(default, TagSet.Of(ice, heavy)).Matches(tags), Is.True, "any of");
            Assert.That(new TagQuery(default, TagSet.Of(ice)).Matches(tags), Is.False);
            Assert.That(new TagQuery(default, default, TagSet.Of(ice)).Matches(tags), Is.True, "none of");
            Assert.That(new TagQuery(default, default, TagSet.Of(fire)).Matches(tags), Is.False);
        }

        [Test]
        public void A_parent_matches_anything_carrying_a_child() {
            var elemental = Tag("Elemental");
            var fire = Tag("Fire", elemental);
            var inferno = Tag("Inferno", fire);
            var other = Tag("Other");

            Assert.That(TagQuery.MustHave(elemental).Matches(new List<TagDefinition> { inferno }), Is.True, "grandparent");
            Assert.That(TagQuery.MustHave(fire).Matches(new List<TagDefinition> { elemental }), Is.False, "a parent is not its child");
            Assert.That(TagQuery.MustHave(elemental).Matches(new List<TagDefinition> { other }), Is.False);
            Assert.That(TagQuery.Has(new List<TagDefinition> { fire }, fire), Is.True);
        }

        [Test]
        public void A_cyclic_parent_chain_cannot_hang_a_query_or_the_registry() {
            var a = Tag("A");
            var b = Tag("B", a);
            Set(a, "_parent", b);

            Assert.That(a.IsOrDescendsFrom(Tag("Elsewhere")), Is.False);
            using (var failures = new FailureCapture()) {
                _registry.GetOrAdd(a);
                _registry.GetOrAdd(b);
                Assert.That(failures.Messages, Has.Some.Match("loops"));
            }
        }

        // ---- the state ----

        [Test]
        public void A_tag_stays_present_until_the_last_source_removes_it() {
            var state = State();
            var stunned = Tag("Stunned");

            Assert.That(state.Add(stunned, Source("effect")), Is.True);
            Assert.That(state.Add(stunned, Source("item")), Is.True);
            Assert.That(state.SourceCount(stunned), Is.EqualTo(2));

            state.Remove(stunned, Source("effect"));
            Assert.That(state.Has(stunned), Is.True, "the item still gives it");

            state.Remove(stunned, Source("item"));
            Assert.That(state.Has(stunned), Is.False);
        }

        [Test]
        public void One_source_adding_a_tag_twice_counts_once() {
            var state = State();
            var tag = Tag("Burning");

            Assert.That(state.Add(tag, Source("a")), Is.True);
            Assert.That(state.Add(tag, Source("a")), Is.False);
            Assert.That(state.SourceCount(tag), Is.EqualTo(1));
            Assert.That(state.Remove(tag, Source("b")), Is.False, "a source that never held it removes nothing");
        }

        [Test]
        public void Remove_all_takes_away_everything_one_source_added_and_nothing_else() {
            var state = State();
            var a = Tag("A");
            var b = Tag("B");
            state.Add(a, Source("effect"));
            state.Add(b, Source("effect"));
            state.Add(b, Source("item"));

            state.RemoveAll(Source("effect"));

            Assert.That(state.Has(a), Is.False);
            Assert.That(state.Has(b), Is.True);
        }

        [Test]
        public void Has_is_true_for_a_parent_of_a_present_tag() {
            var elemental = Tag("Elemental");
            var fire = Tag("Fire", elemental);
            var state = State();

            state.Add(fire, Source("x"));
            Assert.That(state.Has(elemental), Is.True);
            Assert.That(state.Matches(TagQuery.MustHave(elemental)), Is.True);

            state.Remove(fire, Source("x"));
            Assert.That(state.Has(elemental), Is.False);
        }

        [Test]
        public void The_state_matches_all_any_and_none() {
            var a = Tag("A");
            var b = Tag("B");
            var c = Tag("C");
            var state = State();
            state.Add(a, Source("x"));
            state.Add(b, Source("x"));

            Assert.That(state.Matches(TagQuery.MustHave(a, b)), Is.True);
            Assert.That(state.Matches(TagQuery.MustHave(a, c)), Is.False);
            Assert.That(state.Matches(new TagQuery(default, TagSet.Of(c, b))), Is.True);
            Assert.That(state.Matches(new TagQuery(default, default, TagSet.Of(c))), Is.True);
            Assert.That(state.Matches(new TagQuery(default, default, TagSet.Of(a))), Is.False);
            Assert.That(state.Matches(new TagQuery()), Is.True);
        }

        [Test]
        public void The_local_events_fire_only_when_a_tag_goes_between_absent_and_present() {
            var state = State();
            var tag = Tag("Rolling");
            var added = 0;
            var removed = 0;
            state.Added += t => added++;
            state.Removed += t => removed++;

            state.Add(tag, Source("a"));
            state.Add(tag, Source("b"));
            Assert.That(added, Is.EqualTo(1), "the second source changes the count, not the presence");

            state.Remove(tag, Source("a"));
            Assert.That(removed, Is.EqualTo(0));
            state.Remove(tag, Source("b"));
            Assert.That(removed, Is.EqualTo(1));
        }

        [Test]
        public void Remove_all_raises_removed_once_for_each_tag_that_left() {
            var state = State();
            var a = Tag("A");
            var b = Tag("B");
            var left = new List<TagDefinition>();
            state.Removed += left.Add;
            state.Add(a, Source("s"));
            state.Add(b, Source("s"));

            state.RemoveAll(Source("s"));

            Assert.That(left, Is.EquivalentTo(new[] { a, b }));
        }

        [Test]
        public void The_bus_gets_an_event_only_for_a_tag_with_the_bus_flag() {
            var owner = UniqueId.FromKey("test.hero");
            var state = State(owner);
            var quiet = Tag("Rolling", bus: false);
            var loud = Tag("Staggered", bus: true);
            var added = new List<TagAdded>();
            var removed = new List<TagRemoved>();
            _bus.Subscribe<TagAdded>(_life, added.Add);
            _bus.Subscribe<TagRemoved>(_life, removed.Add);

            state.Add(quiet, Source("a"));
            state.Add(loud, Source("a"));
            state.Add(loud, Source("b"));
            state.Remove(quiet, Source("a"));
            state.Remove(loud, Source("a"));
            state.Remove(loud, Source("b"));

            Assert.That(added.Count, Is.EqualTo(1));
            Assert.That(added[0].Tag, Is.SameAs(loud));
            Assert.That(added[0].Entity, Is.EqualTo(owner));
            Assert.That(removed.Count, Is.EqualTo(1));
            Assert.That(removed[0].Tag, Is.SameAs(loud));
        }

        // ---- the registry ----

        [Test]
        public void A_tag_added_later_never_renumbers_an_existing_one() {
            var first = Tag("First");
            var state = State();
            state.Add(first, Source("x"));
            var firstIndex = _registry.IndexOf(first);

            // Enough new tags to need a second bitset word.
            var more = new List<TagDefinition>();
            for (var i = 0; i < 70; i++) more.Add(Tag("More" + i));
            state.Add(more[69], Source("x"));

            Assert.That(_registry.IndexOf(first), Is.EqualTo(firstIndex));
            Assert.That(state.Has(first), Is.True, "bits set before the registry grew are kept");
            Assert.That(state.Has(more[69]), Is.True);
            Assert.That(state.Has(more[3]), Is.False);
        }

        [Test]
        public void A_parent_is_numbered_before_its_child() {
            var parent = Tag("Parent");
            var child = Tag("Child", parent);

            _registry.GetOrAdd(child);

            Assert.That(_registry.IndexOf(parent), Is.LessThan(_registry.IndexOf(child)));
        }

        [Test]
        public void The_registry_is_filled_from_the_definition_registry_in_a_fixed_order() {
            var definitions = new DefinitionRegistry();
            var a = Tag("A");
            var b = Tag("B");
            definitions.Register(a);
            definitions.Register(b);

            _registry.AddFrom(definitions);
            var other = new TagRegistry();
            other.AddFrom(definitions);

            Assert.That(_registry.Count, Is.EqualTo(2));
            Assert.That(other.IndexOf(a), Is.EqualTo(_registry.IndexOf(a)));
        }

        [Test]
        public void A_query_allocates_nothing() {
            var elemental = Tag("Elemental");
            var fire = Tag("Fire", elemental);
            var other = Tag("Other");
            var state = State();
            state.Add(fire, Source("x"));
            var query = new TagQuery(TagSet.Of(elemental), TagSet.Of(fire, other), TagSet.Of(other));
            var list = new List<TagDefinition> { fire };
            state.Matches(query);

            AllocationAssert.AssertNoAllocations(() => {
                state.Has(elemental);
                state.Matches(query);
                query.Matches(list);
            });
        }

        // ---- on the entity model ----

        [Test]
        public void An_entity_model_has_tags_and_its_definitions_permanent_tags() {
            var player = Tag("Player");
            var definition = ScriptableObject.CreateInstance<EntityDefinition>();
            _made.Add(definition);
            Set(definition, "_permanentTags", TagSet.Of(player));
            var registry = new IdentityRegistry();
            var model = new EntityModel(UniqueId.FromKey("test.hero"), definition, _life, new GameClock(new ManualClockSource()), registry, _registry, _bus);

            Assert.That(model.Tags.Has(player), Is.True);
            Assert.That(model.Tags.SourceCount(player), Is.EqualTo(1));
        }

        [Test]
        public void Destroying_the_entity_clears_its_tags() {
            var tag = Tag("Burning");
            var model = new EntityModel(UniqueId.FromKey("test.hero"), null, _life, new GameClock(new ManualClockSource()), new IdentityRegistry(), _registry, _bus);
            model.Tags.Add(tag, Source("fire"));

            model.Destroy();

            Assert.That(model.Tags.Has(tag), Is.False);
        }

        // ---- the condition ----

        [Test]
        public void The_has_tags_condition_tests_the_self_or_target_entity() {
            var tag = Tag("Stunned");
            var clock = new GameClock(new ManualClockSource());
            var self = new EntityModel(UniqueId.FromKey("test.self"), null, _life, clock, new IdentityRegistry(), _registry, _bus);
            var target = new EntityModel(UniqueId.FromKey("test.target"), null, _life, clock, new IdentityRegistry(), _registry, _bus);
            target.Tags.Add(tag, Source("x"));
            var context = new ConditionContext { Self = self, Target = target };

            Assert.That(new HasTags(TagQuery.MustHave(tag)).Evaluate(context).Passed, Is.False);
            Assert.That(new HasTags(TagQuery.MustHave(tag), HasTags.Subject.Target).Evaluate(context).Passed, Is.True);
            Assert.That(new HasTags(TagQuery.MustHave(tag), HasTags.Subject.Target).Evaluate(new ConditionContext { Self = self }).Passed, Is.False, "no target fails");
        }

        // ---- combat data ----

        [Test]
        public void A_hit_carrying_a_child_tag_has_its_parent() {
            var elemental = Tag("Elemental");
            var fire = Tag("Fire", elemental);
            var unrelated = Tag("Unrelated");
            var hit = new Combat.HitInfo(new List<Combat.StatisticDamage>(), new List<TagDefinition> { fire });

            Assert.That(hit.HasTag(fire), Is.True);
            Assert.That(hit.HasTag(elemental), Is.True);
            Assert.That(hit.HasTag(unrelated), Is.False);
        }

        [Test]
        public void A_hit_effect_row_can_ask_for_any_and_none_and_matches_parents() {
            var elemental = Tag("Elemental");
            var fire = Tag("Fire", elemental);
            var ice = Tag("Ice", elemental);
            var heavy = Tag("Heavy");
            var rule = new Combat.HitEffects.HitEffectRule();
            Set(rule, "_attack", new TagQuery(TagSet.Of(elemental), default, TagSet.Of(heavy)));

            Assert.That(rule.Matches(new List<TagDefinition> { fire }, new List<TagDefinition>()), Is.True, "a Fire hit is Elemental");
            Assert.That(rule.Matches(new List<TagDefinition> { ice }, new List<TagDefinition>()), Is.True);
            Assert.That(rule.Matches(new List<TagDefinition> { fire, heavy }, new List<TagDefinition>()), Is.False, "none of Heavy");
            Assert.That(rule.Matches(new List<TagDefinition>(), new List<TagDefinition>()), Is.False);
            Assert.That(rule.Specificity, Is.EqualTo(2));
        }

        [Test]
        public void A_hit_effect_row_still_reads_its_old_lists_until_they_are_migrated() {
            var fire = Tag("Fire");
            var rule = new Combat.HitEffects.HitEffectRule();
            Set(rule, "_attackTags", new List<TagDefinition> { fire });

            Assert.That(rule.Matches(new List<TagDefinition> { fire }, new List<TagDefinition>()), Is.True);
            Assert.That(rule.Matches(new List<TagDefinition>(), new List<TagDefinition>()), Is.False);
            Assert.That(rule.Specificity, Is.EqualTo(1));
        }
    }
}
