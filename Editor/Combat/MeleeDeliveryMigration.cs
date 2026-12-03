using System.Collections.Generic;
using BBUnity.Combat;
using BBUnity.Combat.Delivery;
using BBUnity.Content;
using BBUnity.Editor.Migrations;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Combat {

    /// <summary>
    /// Moves each combat action mount's collider prefab onto its action (Todos 5.8): the action gets a Delivers trait holding a
    /// <see cref="MeleeDelivery"/> (the prefab as an <c>AssetRef</c>) and the mount's interim collider field is cleared. Scans every prefab with a
    /// Combat Action Controller. An action that is shared by mounts with different colliders, or that already delivers another way, is reported
    /// and left alone rather than guessed at. Prefab instances in scenes that override a mount are not touched. Safe to run twice.
    /// </summary>
    public sealed class MeleeDeliveryMigration : IMigration {

        private readonly IReadOnlyList<string> _prefabs;

        /// <summary>Scans every prefab in the project.</summary>
        public MeleeDeliveryMigration() { }

        /// <summary>Scans only these prefab paths (tests).</summary>
        public MeleeDeliveryMigration(IReadOnlyList<string> prefabPaths) {
            _prefabs = prefabPaths;
        }

        public string Id => "5.8.melee-delivery";

        public string Description => "Move each mount's collider prefab onto its action as a melee delivery.";

        public MigrationReport Run(bool dryRun) {
            var report = new MigrationReport(Id, dryRun);
            var planned = new Dictionary<CombatActionDefinition, GameObject>();

            foreach (var path in PrefabPaths()) {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || asset.GetComponentsInChildren<CombatActionController>(true).Length == 0) continue;

                var contents = PrefabUtility.LoadPrefabContents(path);
                try {
                    var changed = false;
                    foreach (var controller in contents.GetComponentsInChildren<CombatActionController>(true)) {
                        changed |= MigrateController(path, controller, planned, dryRun, report);
                    }
                    if (changed && !dryRun) PrefabUtility.SaveAsPrefabAsset(contents, path);
                } finally {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }

            if (!dryRun) AssetDatabase.SaveAssets();
            return report;
        }

        private IEnumerable<string> PrefabPaths() {
            if (_prefabs != null) return _prefabs;
            var paths = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" })) paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            return paths;
        }

        private static bool MigrateController(string path, CombatActionController controller, Dictionary<CombatActionDefinition, GameObject> planned, bool dryRun, MigrationReport report) {
            var serialized = new SerializedObject(controller);
            var mounts = serialized.FindProperty("_mounts");
            var changed = false;

            for (var i = 0; i < mounts.arraySize; i++) {
                var mount = mounts.GetArrayElementAtIndex(i);
                var colliderProperty = mount.FindPropertyRelative("_collider");
                var collider = colliderProperty.objectReferenceValue as CombatActionCollider;
                if (collider == null) continue;

                var name = mount.FindPropertyRelative("_name").stringValue;
                var action = mount.FindPropertyRelative("_action").objectReferenceValue as CombatActionDefinition;
                if (action == null) {
                    report.Errors.Add(path + ": mount '" + name + "' has a collider but no action, so there is nothing to move it to.");
                    continue;
                }
                if (!AssetDatabase.Contains(collider)) {
                    report.Errors.Add(path + ": mount '" + name + "' points at a collider that is not a project prefab.");
                    continue;
                }

                var prefab = collider.gameObject;
                if (!Agrees(action, prefab, planned, path, name, report)) continue;

                if (!planned.ContainsKey(action) && action.Get<IHasDelivery>() == null) {
                    report.Changes.Add(path + ": give action " + action.name + " a melee delivery of " + prefab.name + " (from mount '" + name + "').");
                    planned[action] = prefab;
                    if (!dryRun) {
                        action.AddTrait(new Delivers(new MeleeDelivery(new AssetRef<GameObject>(prefab))));
                        EditorUtility.SetDirty(action);
                    }
                }

                report.Changes.Add(path + ": clear the interim collider of mount '" + name + "'.");
                changed = true;
                if (!dryRun) colliderProperty.objectReferenceValue = null;
            }

            if (changed && !dryRun) serialized.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        // The action must not already deliver some other way, or with a different collider (a shared action cannot take two).
        private static bool Agrees(CombatActionDefinition action, GameObject prefab, Dictionary<CombatActionDefinition, GameObject> planned, string path, string mount, MigrationReport report) {
            GameObject plannedPrefab;
            if (planned.TryGetValue(action, out plannedPrefab)) {
                if (plannedPrefab == prefab) return true;
                report.Errors.Add(path + ": mount '" + mount + "' uses action " + action.name + " with " + prefab.name + ", but another mount gave it " + plannedPrefab.name + ". Give each its own action.");
                return false;
            }

            var existing = action.Get<IHasDelivery>();
            if (existing == null) return true;

            var melee = existing.Delivery as MeleeDelivery;
            if (melee != null && melee.Collider.Asset == prefab) return true;

            report.Errors.Add(path + ": action " + action.name + " already delivers another way than " + prefab.name + ", so mount '" + mount + "' was left alone.");
            return false;
        }
    }
}
