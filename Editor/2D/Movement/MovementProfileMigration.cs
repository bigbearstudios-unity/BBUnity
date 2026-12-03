using System.Collections.Generic;
using BBUnity.Editor.Migrations;
using BBUnity.Movement;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Movement {

    /// <summary>
    /// Copies the numbers and layers on each platforming movement controller's old fields into a <see cref="MovementProfileDefinition"/> and
    /// a <see cref="CollisionProfileDefinition"/>, and assigns them (Todos 6.5 data). The body size comes from the capsule. The old fields
    /// are left as they are. Only prefabs are changed. Safe to run twice: a controller that has both profiles is left alone.
    /// </summary>
    public sealed class MovementProfileMigration : IMigration {

        public const string DefaultOutputFolder = "Assets/BBUnity/Movement";

        private readonly string _searchFolder;
        private readonly string _outputFolder;

        public MovementProfileMigration() : this("Assets", DefaultOutputFolder) { }

        public MovementProfileMigration(string searchFolder, string outputFolder) {
            _searchFolder = searchFolder;
            _outputFolder = outputFolder;
        }

        public string Id => "6.5.movement-profiles";

        public string Description => "Create a movement profile and a collision profile from each platforming movement controller's old settings, and assign them.";

        public MigrationReport Run(bool dryRun) {
            var report = new MigrationReport(Id, dryRun);
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { _searchFolder })) {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null || !Needs(prefab)) continue;
                Migrate(path, report, dryRun);
            }
            return report;
        }

        private static bool Needs(GameObject prefab) {
            foreach (var controller in prefab.GetComponentsInChildren<PlatformingMovementController>(true)) {
                if (controller.Profile == null || controller.CollisionProfile == null) return true;
            }
            return false;
        }

        private void Migrate(string path, MigrationReport report, bool dryRun) {
            var contents = PrefabUtility.LoadPrefabContents(path);
            try {
                var changed = false;
                foreach (var controller in contents.GetComponentsInChildren<PlatformingMovementController>(true)) {
                    var name = System.IO.Path.GetFileNameWithoutExtension(path);
                    if (controller.gameObject != contents) name += "_" + controller.gameObject.name;
                    var serialized = new SerializedObject(controller);

                    if (controller.Profile == null) {
                        var target = _outputFolder + "/" + name + "_Movement.asset";
                        report.Changes.Add(path + ": create " + target + " from the controller's settings and assign it.");
                        if (!dryRun) {
                            var profile = Create<MovementProfileDefinition>(target);
                            var capsule = controller.GetComponent<CapsuleCollider2D>();
                            profile.Configure(controller.BuildLegacyNumbers(), capsule != null ? capsule.size : new Vector2(1f, 2f));
                            EditorUtility.SetDirty(profile);
                            serialized.FindProperty("_profile").objectReferenceValue = profile;
                            changed = true;
                        }
                    }

                    if (controller.CollisionProfile == null) {
                        var target = _outputFolder + "/" + name + "_Collision.asset";
                        report.Changes.Add(path + ": create " + target + " from the controller's layers and assign it.");
                        if (!dryRun) {
                            var collision = Create<CollisionProfileDefinition>(target);
                            collision.Configure(controller.LegacyGroundLayers, controller.LegacyPlatformLayers, controller.LegacySkinDistance);
                            EditorUtility.SetDirty(collision);
                            serialized.FindProperty("_collisionProfile").objectReferenceValue = collision;
                            changed = true;
                        }
                    }

                    if (changed) serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                if (!changed) return;
                AssetDatabase.SaveAssets();
                PrefabUtility.SaveAsPrefabAsset(contents, path);
                AssetDatabase.SaveAssets();
            } finally {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private T Create<T>(string path) where T : ScriptableObject {
            EnsureFolder(_outputFolder);
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = System.IO.Path.GetFileNameWithoutExtension(path);
            // Never overwrite: a profile someone has already tuned keeps its place.
            AssetDatabase.CreateAsset(asset, AssetDatabase.GenerateUniqueAssetPath(path));
            return asset;
        }

        private static void EnsureFolder(string folder) {
            var segments = folder.Split('/');
            var parent = segments[0];
            for (var i = 1; i < segments.Length; i++) {
                var path = parent + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, segments[i]);
                parent = path;
            }
        }
    }
}
