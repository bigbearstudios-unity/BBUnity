using BBUnity.Combat;
using System.Collections.Generic;
using BBUnity.Combat.Delivery;
using BBUnity.Combat.Tests;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Combat.Tests {

    public class MeleeDeliveryMigrationTests {

        private const string Root = "Assets/BBUnity Melee Delivery Migration Test";
        private const string SlashPrefab = Root + "/Slash.prefab";
        private const string ClawPrefab = Root + "/Claw.prefab";
        private const string AttackerPrefab = Root + "/Attacker.prefab";

        private CombatActionDefinition _slash;
        private CombatActionDefinition _claw;

        [SetUp]
        public void SetUp() {
            TearDown();
            AssetDatabase.CreateFolder("Assets", "BBUnity Melee Delivery Migration Test");
            SaveCollider(SlashPrefab);
            SaveCollider(ClawPrefab);
            _slash = SaveAction("Slash");
            _claw = SaveAction("Claw");
        }

        [TearDown]
        public void TearDown() {
            if (AssetDatabase.IsValidFolder(Root)) AssetDatabase.DeleteAsset(Root);
        }

        private static void SaveCollider(string path) {
            var go = new GameObject("Collider");
            go.AddComponent<TestCombatActionCollider>();
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }

        private static CombatActionDefinition SaveAction(string name) {
            var action = ScriptableObject.CreateInstance<CombatActionDefinition>();
            AssetDatabase.CreateAsset(action, Root + "/" + name + ".asset");
            return action;
        }

        // An attacker prefab whose mounts are (name, action, collider prefab) triples; a null action or collider is left empty.
        private static void SaveAttacker(params (string name, CombatActionDefinition action, string collider)[] mounts) {
            var go = new GameObject("Attacker");
            var controller = go.AddComponent<CombatActionController>();
            var serialized = new SerializedObject(controller);
            var list = serialized.FindProperty("_mounts");
            list.arraySize = mounts.Length;
            for (var i = 0; i < mounts.Length; i++) {
                var mount = list.GetArrayElementAtIndex(i);
                mount.FindPropertyRelative("_name").stringValue = mounts[i].name;
                mount.FindPropertyRelative("_action").objectReferenceValue = mounts[i].action;
                if (mounts[i].collider != null) {
                    mount.FindPropertyRelative("_collider").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(mounts[i].collider).GetComponent<CombatActionCollider>();
                }
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(go, AttackerPrefab);
            Object.DestroyImmediate(go);
        }

        private static MeleeDeliveryMigration Migration() {
            return new MeleeDeliveryMigration(new List<string> { AttackerPrefab });
        }

        private static CombatActionCollider MountCollider(int index) {
            var controller = AssetDatabase.LoadAssetAtPath<GameObject>(AttackerPrefab).GetComponent<CombatActionController>();
            return new SerializedObject(controller).FindProperty("_mounts").GetArrayElementAtIndex(index).FindPropertyRelative("_collider").objectReferenceValue as CombatActionCollider;
        }

        [Test]
        public void A_dry_run_reports_the_moves_and_changes_nothing() {
            SaveAttacker(("Slash", _slash, SlashPrefab));

            var report = Migration().Run(true);

            Assert.That(report.Succeeded, Is.True, string.Join("\n", report.Errors));
            Assert.That(report.Changes.Count, Is.EqualTo(2));
            Assert.That(_slash.Get<IHasDelivery>(), Is.Null);
            Assert.That(MountCollider(0), Is.Not.Null);
        }

        [Test]
        public void Applying_gives_each_action_a_melee_delivery_of_its_mounts_collider_and_clears_the_mount() {
            SaveAttacker(("Slash", _slash, SlashPrefab), ("Claw", _claw, ClawPrefab));

            var report = Migration().Run(false);

            Assert.That(report.Succeeded, Is.True, string.Join("\n", report.Errors));
            var slash = _slash.Get<IHasDelivery>().Delivery as MeleeDelivery;
            var claw = _claw.Get<IHasDelivery>().Delivery as MeleeDelivery;
            Assert.That(slash, Is.Not.Null);
            Assert.That(slash.Collider.Asset, Is.SameAs(AssetDatabase.LoadAssetAtPath<GameObject>(SlashPrefab)));
            Assert.That(claw.Collider.Asset, Is.SameAs(AssetDatabase.LoadAssetAtPath<GameObject>(ClawPrefab)));
            Assert.That(MountCollider(0), Is.Null);
            Assert.That(MountCollider(1), Is.Null);
        }

        [Test]
        public void Running_it_twice_changes_nothing_the_second_time() {
            SaveAttacker(("Slash", _slash, SlashPrefab));
            Migration().Run(false);

            var second = Migration().Run(false);

            Assert.That(second.Succeeded, Is.True);
            Assert.That(second.Changes.Count, Is.EqualTo(0), string.Join("\n", second.Changes));
        }

        [Test]
        public void Two_mounts_sharing_an_action_with_the_same_collider_are_both_cleared() {
            SaveAttacker(("Slash A", _slash, SlashPrefab), ("Slash B", _slash, SlashPrefab));

            var report = Migration().Run(false);

            Assert.That(report.Succeeded, Is.True, string.Join("\n", report.Errors));
            Assert.That(MountCollider(0), Is.Null);
            Assert.That(MountCollider(1), Is.Null);
        }

        [Test]
        public void An_action_shared_by_mounts_with_different_colliders_is_reported_and_left_alone() {
            SaveAttacker(("Slash", _slash, SlashPrefab), ("Other", _slash, ClawPrefab));

            var report = Migration().Run(false);

            Assert.That(report.Succeeded, Is.False);
            Assert.That(MountCollider(1), Is.Not.Null, "the clashing mount keeps its collider");
        }

        [Test]
        public void A_mount_with_a_collider_and_no_action_is_reported() {
            SaveAttacker(("Slash", null, SlashPrefab));

            var report = Migration().Run(false);

            Assert.That(report.Succeeded, Is.False);
            Assert.That(MountCollider(0), Is.Not.Null);
        }

        [Test]
        public void An_action_that_already_delivers_another_way_is_reported_and_left_alone() {
            _slash.AddTrait(new Delivers(new ProjectileDelivery()));
            SaveAttacker(("Slash", _slash, SlashPrefab));

            var report = Migration().Run(false);

            Assert.That(report.Succeeded, Is.False);
            Assert.That(_slash.Get<IHasDelivery>().Delivery, Is.TypeOf<ProjectileDelivery>());
        }
    }
}
