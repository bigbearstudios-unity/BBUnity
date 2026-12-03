using System.Collections.Generic;
using BBUnity.Entities.Building;
using BBUnity.Statistics;
using BBUnity.Tags;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Tags.Tests {

    public class TagReferencesTests {

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown() {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private T Make<T>(string name) where T : ScriptableObject {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            _made.Add(asset);
            return asset;
        }

        // Puts the tag in a TagSet field (a list inside a struct) the way the inspector would.
        private static void AddToTagSet(Object owner, string setField, TagDefinition tag) {
            var serialized = new SerializedObject(owner);
            var list = serialized.FindProperty(setField + "._tags");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = tag;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void An_asset_that_lists_the_tag_is_found_with_its_owner_type_and_property() {
            var fire = Make<TagDefinition>("Fire");
            var health = Make<ResourceStatisticDefinition>("Health");
            AddToTagSet(health, "_tags", fire);

            var found = TagReferences.Find(fire, new Object[] { health });

            Assert.That(found.Count, Is.EqualTo(1));
            Assert.That(found[0].Owner, Is.SameAs(health));
            Assert.That(found[0].OwnerType, Is.EqualTo("Statistic"));
            Assert.That(found[0].Property, Does.StartWith("_tags"));
        }

        [Test]
        public void Assets_that_do_not_use_the_tag_are_not_listed() {
            var fire = Make<TagDefinition>("Fire");
            var ice = Make<TagDefinition>("Ice");
            var health = Make<ResourceStatisticDefinition>("Health");
            AddToTagSet(health, "_tags", ice);

            Assert.That(TagReferences.Find(fire, new Object[] { health }), Is.Empty);
        }

        [Test]
        public void A_child_tag_references_its_parent_and_the_tag_does_not_reference_itself() {
            var elemental = Make<TagDefinition>("Elemental");
            var fire = Make<TagDefinition>("Fire");
            var serialized = new SerializedObject(fire);
            serialized.FindProperty("_parent").objectReferenceValue = elemental;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var found = TagReferences.Find(elemental, new Object[] { elemental, fire });

            Assert.That(found.Count, Is.EqualTo(1));
            Assert.That(found[0].Owner, Is.SameAs(fire));
            Assert.That(found[0].OwnerType, Is.EqualTo("Tag"));
        }

        [Test]
        public void Each_use_in_one_asset_is_its_own_reference() {
            var fire = Make<TagDefinition>("Fire");
            var health = Make<ResourceStatisticDefinition>("Health");
            AddToTagSet(health, "_tags", fire);
            AddToTagSet(health, "_tags", fire);

            Assert.That(TagReferences.Find(fire, new Object[] { health }).Count, Is.EqualTo(2));
        }

        [Test]
        public void The_owner_types_are_listed_once_each_and_the_filter_keeps_one_type() {
            var fire = Make<TagDefinition>("Fire");
            var health = Make<ResourceStatisticDefinition>("Health");
            var poise = Make<ValueStatisticDefinition>("Poise");
            var entity = Make<EntityDefinition>("Brute");
            AddToTagSet(health, "_tags", fire);
            AddToTagSet(poise, "_tags", fire);
            AddToTagSet(entity, "_permanentTags", fire);

            var found = TagReferences.Find(fire, new Object[] { health, poise, entity });

            Assert.That(TagReferences.OwnerTypes(found), Is.EqualTo(new[] { "Entity", "Statistic" }));
            Assert.That(TagReferences.Filter(found, "Statistic").Count, Is.EqualTo(2));
            Assert.That(TagReferences.Filter(found, "Entity").Count, Is.EqualTo(1));
            Assert.That(TagReferences.Filter(found, null).Count, Is.EqualTo(3), "no filter shows everything");
        }

        [Test]
        public void An_owner_with_no_special_name_shows_its_class_name_without_Definition() {
            var set = Make<StatisticSetDefinition>("Set");
            Assert.That(TagReferences.OwnerTypeOf(set), Is.EqualTo("Statistic Set"));
            Assert.That(TagReferences.OwnerTypeOf(Make<CombatTestWeaponDefinition>("Sword")), Is.EqualTo("Combat Test Weapon"));
        }

        private sealed class CombatTestWeaponDefinition : ScriptableObject { }
    }
}
