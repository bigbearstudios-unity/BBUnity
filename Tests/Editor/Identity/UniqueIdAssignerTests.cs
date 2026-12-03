using System.Collections.Generic;
using BBUnity.Editor.Identity;
using BBUnity.Identity;
using BBUnity.Identity.Tests;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BBUnity.Editor.Identity.Tests {

    public class UniqueIdAssignerTests {

        private Scene _scene;

        [SetUp]
        public void SetUp() {
            // A preview scene is separate from the open scenes, so the test never needs the open scene saved or changed.
            _scene = EditorSceneManager.NewPreviewScene();
        }

        [TearDown]
        public void TearDown() {
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        private TestUnique Add(string name, Transform parent = null) {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, _scene);
            if (parent != null) go.transform.SetParent(parent, false);
            return go.AddComponent<TestUnique>();
        }

        [Test]
        public void Every_object_without_an_id_gets_one_including_inactive_and_nested_objects() {
            var a = Add("a");
            var b = Add("b");
            b.gameObject.SetActive(false);
            var c = Add("c", a.transform);

            var report = UniqueIdAssigner.Assign(_scene);

            Assert.That(report.Scanned, Is.EqualTo(3));
            Assert.That(report.Assigned, Is.EqualTo(3));
            Assert.That(a.HasId && b.HasId && c.HasId, Is.True);
            Assert.That(a.Id.IsPersistent, Is.True);
        }

        [Test]
        public void Ids_are_distinct_and_a_second_run_changes_nothing() {
            var a = Add("a");
            var b = Add("b");
            UniqueIdAssigner.Assign(_scene);
            var firstA = a.Id;
            var firstB = b.Id;
            Assert.That(firstA, Is.Not.EqualTo(firstB));

            var report = UniqueIdAssigner.Assign(_scene);

            Assert.That(report.ChangedAnything, Is.False);
            Assert.That(a.Id, Is.EqualTo(firstA));
            Assert.That(b.Id, Is.EqualTo(firstB));
        }

        [Test]
        public void A_copied_id_is_regenerated_on_the_later_object_and_the_first_keeps_its_id() {
            var first = Add("first");
            UniqueIdAssigner.Assign(_scene);
            var original = first.Id;
            var copy = Add("copy");
            copy.AssignId(original);

            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("same id as 'first'"));
            var report = UniqueIdAssigner.Assign(_scene);

            Assert.That(report.Regenerated, Is.EqualTo(1));
            Assert.That(first.Id, Is.EqualTo(original));
            Assert.That(copy.Id, Is.Not.EqualTo(original));
        }

        [Test]
        public void Two_objects_with_the_same_readable_override_are_reported_and_not_changed() {
            var a = Add("a");
            var b = Add("b");
            foreach (var behaviour in new[] { a, b }) {
                var serialized = new SerializedObject(behaviour);
                serialized.FindProperty("_overrideKey").stringValue = "base.boss";
                serialized.ApplyModifiedProperties();
            }

            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("share the readable id"));
            var report = UniqueIdAssigner.Assign(_scene);

            Assert.That(report.OverrideConflicts.Count, Is.EqualTo(1));
            Assert.That(report.Regenerated, Is.EqualTo(0));
            Assert.That(a.Id.Text, Is.EqualTo("base.boss"));
        }

        [Test]
        public void Prefab_assets_are_left_blank() {
            var path = "Assets/__UniqueIdAssignerTest.prefab";
            var go = new GameObject("prefab");
            go.AddComponent<TestUnique>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            try {
                Assert.That(prefab.GetComponent<TestUnique>().HasId, Is.False);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, _scene);
                UniqueIdAssigner.Assign(_scene);
                Assert.That(instance.GetComponent<TestUnique>().HasId, Is.True);
                Assert.That(prefab.GetComponent<TestUnique>().HasId, Is.False);
            } finally {
                AssetDatabase.DeleteAsset(path);
            }
        }
    }

    public class DefinitionRegistryBuilderTests {

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown() {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private TestDefinition Def(string key, string name) {
            var d = TestDefinition.Create(UniqueId.FromKey(key), name);
            _made.Add(d);
            return d;
        }

        [Test]
        public void Collect_orders_by_id_and_takes_the_source_from_the_id_prefix() {
            var b = Def("pack.b", "b");
            var a = Def("base.a", "a");
            var generated = TestDefinition.Create(UniqueId.New(), "g");
            _made.Add(generated);

            var entries = DefinitionRegistryBuilder.Collect(new ScriptableObject[] { b, generated, a }, null);

            Assert.That(entries.Count, Is.EqualTo(3));
            var sources = new Dictionary<Object, string>();
            foreach (var e in entries) sources[e.Definition] = e.Source;
            Assert.That(sources[a], Is.EqualTo("base"));
            Assert.That(sources[b], Is.EqualTo("pack"));
            Assert.That(sources[generated], Is.EqualTo("base"));
            // Sorted by id text, so a rebuild gives the same file.
            var ids = entries.ConvertAll(e => ((IIdentified)e.Definition).Id.Text);
            var sorted = new List<string>(ids);
            sorted.Sort(string.CompareOrdinal);
            Assert.That(ids, Is.EqualTo(sorted));
        }

        [Test]
        public void Collect_reports_blank_and_duplicate_ids_and_skips_them() {
            var ok = Def("base.a", "ok");
            var dup = Def("base.a", "dup");
            var blank = TestDefinition.Create(default, "blank");
            _made.Add(blank);
            var notIdentified = ScriptableObject.CreateInstance<DefinitionRegistryAsset>();
            _made.Add(notIdentified);
            var problems = new List<string>();

            var entries = DefinitionRegistryBuilder.Collect(new ScriptableObject[] { ok, dup, blank, notIdentified }, problems);

            Assert.That(entries.Count, Is.EqualTo(1));
            Assert.That(problems.Count, Is.EqualTo(2));
            Assert.That(string.Join("|", problems), Does.Contain("blank").And.Contain("dup"));
        }
    }
}
