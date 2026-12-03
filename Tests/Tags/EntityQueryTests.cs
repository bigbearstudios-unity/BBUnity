using System.Collections.Generic;
using System.Reflection;
using BBUnity.Entities;
using BBUnity.Entities.Building;
using BBUnity.Identity;
using BBUnity.Social;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Tags.Tests {

    public class EntityQueryTests {

        private sealed class TestEntity : Entity { }

        private readonly List<Object> _made = new List<Object>();
        private TestGame _game;

        [SetUp]
        public void SetUp() {
            _game = TestGame.Create();
        }

        [TearDown]
        public void TearDown() {
            _game.Dispose();
            foreach (var made in _made) { if (made != null) Object.DestroyImmediate(made); }
            _made.Clear();
        }

        private TagDefinition Tag(string name, TagDefinition parent = null) {
            var tag = ScriptableObject.CreateInstance<TagDefinition>();
            tag.name = name;
            Set(tag, "_parent", parent);
            Set(tag, "_uniqueId", UniqueId.FromKey("test." + name));
            _made.Add(tag);
            return tag;
        }

        private FactionDefinition Faction(string name) {
            var faction = ScriptableObject.CreateInstance<FactionDefinition>();
            faction.name = name;
            Set(faction, "_uniqueId", UniqueId.FromKey("test.faction." + name));
            _made.Add(faction);
            return faction;
        }

        private static void Set(object target, string field, object value) {
            // Reflection does not return a base class's private fields from a derived type, so walk up.
            FieldInfo info = null;
            for (var type = target.GetType(); info == null && type != null; type = type.BaseType)
                info = type.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            info.SetValue(target, value);
        }

        private EntityModel Model(string key, EntityDefinition definition = null) {
            return new EntityModel(UniqueId.FromKey("test." + key), definition, _game.Session.Lifetime, _game.Session.Clock,
                _game.Session.Identities, _game.Root.Tags, _game.Root.Events, _game.Session.Entities);
        }

        private static UniqueId Source(string key) { return UniqueId.FromKey("test.source." + key); }

        private List<EntityModel> Find(TagQuery query) {
            var results = new List<EntityModel>();
            _game.Session.Entities.FindByTag(query, results);
            return results;
        }

        [Test]
        public void A_data_only_entity_is_found_by_tag() {
            var undead = Tag("Undead");
            var zombie = Model("zombie");
            var human = Model("human");
            zombie.Tags.Add(undead, Source("a"));

            Assert.That(Find(TagQuery.MustHave(undead)), Is.EqualTo(new[] { zombie }));
        }

        [Test]
        public void The_index_follows_tag_changes_and_leaves_when_a_tag_is_removed() {
            var burning = Tag("Burning");
            var model = Model("a");

            Assert.That(Find(TagQuery.MustHave(burning)), Is.Empty);
            model.Tags.Add(burning, Source("fire"));
            Assert.That(Find(TagQuery.MustHave(burning)), Is.EqualTo(new[] { model }));
            model.Tags.Remove(burning, Source("fire"));
            Assert.That(Find(TagQuery.MustHave(burning)), Is.Empty);
        }

        [Test]
        public void An_entity_with_tags_before_it_registered_is_indexed_on_registration() {
            var elemental = Tag("Elemental");
            var definition = ScriptableObject.CreateInstance<EntityDefinition>();
            _made.Add(definition);
            Set(definition, "_permanentTags", TagSet.Of(elemental));

            var model = Model("a", definition);

            Assert.That(Find(TagQuery.MustHave(elemental)), Is.EqualTo(new[] { model }));
        }

        [Test]
        public void A_query_for_a_parent_finds_carriers_of_its_children_once() {
            var elemental = Tag("Elemental");
            var fire = Tag("Fire", elemental);
            var ice = Tag("Ice", elemental);
            var both = Model("both");
            var onlyIce = Model("ice");
            both.Tags.Add(fire, Source("a"));
            both.Tags.Add(ice, Source("a"));
            onlyIce.Tags.Add(ice, Source("a"));

            var found = Find(TagQuery.MustHave(elemental));

            Assert.That(found, Is.EquivalentTo(new[] { both, onlyIce }));
            Assert.That(found.Count, Is.EqualTo(2), "an entity carrying two children is listed once");
        }

        [Test]
        public void Any_and_none_queries_work_without_an_all_tag() {
            var a = Tag("A");
            var b = Tag("B");
            var hasA = Model("a");
            var hasB = Model("b");
            var nothing = Model("none");
            hasA.Tags.Add(a, Source("x"));
            hasB.Tags.Add(b, Source("x"));

            Assert.That(Find(new TagQuery(default, TagSet.Of(a, b))), Is.EquivalentTo(new[] { hasA, hasB }));
            Assert.That(Find(new TagQuery(default, default, TagSet.Of(a))), Is.EquivalentTo(new[] { hasB, nothing }));
            Assert.That(Find(new TagQuery()).Count, Is.EqualTo(3));
        }

        [Test]
        public void A_destroyed_entity_leaves_the_index() {
            var tag = Tag("Marked");
            var faction = Faction("Villagers");
            var model = Model("a");
            model.Tags.Add(tag, Source("x"));
            model.Factions.Override(faction);

            model.Destroy();

            Assert.That(Find(TagQuery.MustHave(tag)), Is.Empty);
            var members = new List<EntityModel>();
            _game.Session.Entities.FindByFaction(faction, members);
            Assert.That(members, Is.Empty);
            Assert.That(_game.Session.Entities.Count, Is.EqualTo(0));
        }

        [Test]
        public void Results_come_back_in_the_same_order_every_time() {
            var tag = Tag("T");
            for (var i = 0; i < 6; i++) Model("e" + i).Tags.Add(tag, Source("x"));

            var first = Find(TagQuery.MustHave(tag));
            var second = Find(TagQuery.MustHave(tag));

            Assert.That(second, Is.EqualTo(first));
        }

        // ---- factions ----

        [Test]
        public void A_faction_trait_puts_an_entity_on_its_sides_and_a_data_only_entity_is_found_by_faction() {
            var villagers = Faction("Villagers");
            var undead = Faction("Undead");
            var definition = ScriptableObject.CreateInstance<EntityDefinition>();
            _made.Add(definition);
            definition.AddTrait(new Faction(villagers));

            var model = Model("a", definition);
            Model("b");

            var found = new List<EntityModel>();
            _game.Session.Entities.FindByFaction(villagers, found);
            Assert.That(found, Is.EqualTo(new[] { model }));
            Assert.That(model.Factions.Has(undead), Is.False);
        }

        [Test]
        public void An_override_moves_the_entity_between_factions_and_clearing_it_restores_them() {
            var villagers = Faction("Villagers");
            var undead = Faction("Undead");
            var definition = ScriptableObject.CreateInstance<EntityDefinition>();
            _made.Add(definition);
            definition.AddTrait(new Faction(villagers));
            var model = Model("a", definition);

            model.Factions.Override(undead);
            Assert.That(model.Factions.IsOverridden, Is.True);
            Assert.That(FindFaction(villagers), Is.Empty);
            Assert.That(FindFaction(undead), Is.EqualTo(new[] { model }));

            model.Factions.ClearOverride();
            Assert.That(FindFaction(villagers), Is.EqualTo(new[] { model }));
            Assert.That(FindFaction(undead), Is.Empty);
        }

        [Test]
        public void Finding_by_faction_can_also_filter_by_tag() {
            var villagers = Faction("Villagers");
            var wounded = Tag("Wounded");
            var a = Model("a");
            var b = Model("b");
            a.Factions.Override(villagers);
            b.Factions.Override(villagers);
            b.Tags.Add(wounded, Source("x"));

            var found = new List<EntityModel>();
            _game.Session.Entities.FindByFaction(villagers, TagQuery.MustHave(wounded), found);

            Assert.That(found, Is.EqualTo(new[] { b }));
        }

        private List<EntityModel> FindFaction(FactionDefinition faction) {
            var results = new List<EntityModel>();
            _game.Session.Entities.FindByFaction(faction, results);
            return results;
        }

        // ---- radius, through the spatial query ----

        private EntityModel ModelWithBody(string key, Vector3 position) {
            var go = new GameObject(key);
            _made.Add(go);
            go.transform.position = position;
            var entity = go.AddComponent<TestEntity>();
            var model = Model(key);
            entity.Attach(model);
            _game.Spatial.Add(go, position);
            return model;
        }

        [Test]
        public void A_radius_search_uses_the_session_spatial_query_and_returns_nearest_first() {
            var far = ModelWithBody("far", new Vector3(4f, 0f, 0f));
            var near = ModelWithBody("near", new Vector3(1f, 0f, 0f));
            ModelWithBody("outside", new Vector3(50f, 0f, 0f));

            var found = new List<EntityModel>();
            _game.Session.Entities.FindInRadius(Vector3.zero, 5f, new TagQuery(), found);

            Assert.That(found, Is.EqualTo(new[] { near, far }));
        }

        [Test]
        public void A_radius_search_applies_the_tag_query_and_never_returns_a_data_only_entity() {
            var hostile = Tag("Hostile");
            var seen = ModelWithBody("seen", new Vector3(1f, 0f, 0f));
            var other = ModelWithBody("other", new Vector3(2f, 0f, 0f));
            var dataOnly = Model("dataOnly");
            seen.Tags.Add(hostile, Source("x"));
            dataOnly.Tags.Add(hostile, Source("x"));

            var found = new List<EntityModel>();
            _game.Session.Entities.FindInRadius(Vector3.zero, 5f, TagQuery.MustHave(hostile), found);

            Assert.That(found, Is.EqualTo(new[] { seen }));
            Assert.That(Find(TagQuery.MustHave(hostile)), Is.EquivalentTo(new[] { seen, dataOnly }), "found by tag, never by radius");
        }
    }
}
