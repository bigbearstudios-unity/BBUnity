using System.Collections.Generic;
using System.Linq;
using BBUnity.Combat;
using BBUnity.Combat.HitEffects;
using BBUnity.Editor.Tags;
using BBUnity.Tags;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Tags.Tests {

    public class TagListMigrationTests {

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown() {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private TagDefinition Tag(string name) {
            var tag = ScriptableObject.CreateInstance<TagDefinition>();
            tag.name = name;
            _made.Add(tag);
            return tag;
        }

        private T Make<T>() where T : ScriptableObject {
            var made = ScriptableObject.CreateInstance<T>();
            made.name = typeof(T).Name;
            _made.Add(made);
            return made;
        }

        private static void FillList(Object target, string path, params TagDefinition[] tags) {
            var so = new SerializedObject(target);
            var list = so.FindProperty(path);
            list.arraySize = tags.Length;
            for (var i = 0; i < tags.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = tags[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static TagListMigration For(params Object[] objects) {
            return new TagListMigration(() => objects);
        }

        [Test]
        public void An_actions_old_tag_list_moves_into_its_tag_set() {
            var fire = Tag("Fire");
            var heavy = Tag("Heavy");
            var action = Make<CombatActionDefinition>();
            FillList(action, "_tags", fire, heavy);

            var report = For(action).Run(false);

            Assert.That(report.Succeeded, Is.True);
            Assert.That(report.Changes.Count, Is.EqualTo(1));
            Assert.That(action.Tags.Tags, Is.EquivalentTo(new[] { fire, heavy }));
            Assert.That(new SerializedObject(action).FindProperty("_tags").arraySize, Is.EqualTo(0), "the old list is emptied");
            Assert.That(new SerializedObject(action).FindProperty("_tagSet._tags").arraySize, Is.EqualTo(2));
        }

        [Test]
        public void A_dry_run_reports_the_change_and_changes_nothing() {
            var action = Make<CombatActionDefinition>();
            FillList(action, "_tags", Tag("Fire"));

            var report = For(action).Run(true);

            Assert.That(report.Changes.Count, Is.EqualTo(1));
            Assert.That(new SerializedObject(action).FindProperty("_tags").arraySize, Is.EqualTo(1));
            Assert.That(new SerializedObject(action).FindProperty("_tagSet._tags").arraySize, Is.EqualTo(0));
        }

        [Test]
        public void Running_it_twice_changes_nothing_the_second_time() {
            var action = Make<CombatActionDefinition>();
            FillList(action, "_tags", Tag("Fire"));
            var migration = For(action);

            migration.Run(false);
            var second = migration.Run(false);

            Assert.That(second.Changes.Count, Is.EqualTo(0));
            Assert.That(action.Tags.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_tag_already_in_the_new_set_is_not_added_twice() {
            var fire = Tag("Fire");
            var action = Make<CombatActionDefinition>();
            FillList(action, "_tags", fire);
            FillList(action, "_tagSet._tags", fire);

            For(action).Run(false);

            Assert.That(action.Tags.Count, Is.EqualTo(1));
        }

        [Test]
        public void Before_the_migration_the_old_list_still_counts()
        {
            var fire = Tag("Fire");
            var action = Make<CombatActionDefinition>();
            FillList(action, "_tags", fire);

            Assert.That(action.Tags.Tags, Is.EqualTo(new[] { fire }));
        }
    }
}
