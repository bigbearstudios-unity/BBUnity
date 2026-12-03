using System.Collections.Generic;
using BBUnity.Identity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BBUnity.Editor.Identity {

    /// <summary>What an assignment run did.</summary>
    public sealed class UniqueIdAssignmentReport {
        public int Scanned;
        public int Assigned;
        public int Regenerated;

        /// <summary>Objects whose readable override id is shared with another object. Overrides are never regenerated.</summary>
        public readonly List<string> OverrideConflicts = new List<string>();

        public bool ChangedAnything => Assigned > 0 || Regenerated > 0;
    }

    /// <summary>
    /// Gives every <see cref="UniqueBehaviour"/> in a scene an id (Stable IDs.md). An object with none gets a new
    /// generated id; when two objects share a generated id, the later one in the hierarchy gets a new id and a warning
    /// names it. Prefab assets are left blank, so instances never share an id. Runs from
    /// <c>BBUnity &gt; Identity &gt; Assign Missing IDs</c> and whenever a scene is saved.
    /// </summary>
    [InitializeOnLoad]
    public static class UniqueIdAssigner {

        static UniqueIdAssigner() {
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            EditorSceneManager.sceneSaving += OnSceneSaving;
        }

        [MenuItem("BBUnity/In Development/Identity/Assign Missing IDs")]
        private static void AssignInOpenScenes() {
            var total = new UniqueIdAssignmentReport();
            for (var i = 0; i < SceneManager.sceneCount; i++) {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                var report = Assign(scene);
                total.Scanned += report.Scanned;
                total.Assigned += report.Assigned;
                total.Regenerated += report.Regenerated;
                if (report.ChangedAnything) EditorSceneManager.MarkSceneDirty(scene);
            }
            Debug.Log("Assign Missing IDs: " + total.Scanned + " objects checked, " + total.Assigned + " assigned, " + total.Regenerated + " regenerated. Save the scenes to keep the ids.");
        }

        private static void OnSceneSaving(Scene scene, string path) {
            Assign(scene);
        }

        /// <summary>Assigns missing ids and regenerates duplicates in one loaded scene. The caller marks the scene dirty.</summary>
        public static UniqueIdAssignmentReport Assign(Scene scene) {
            var report = new UniqueIdAssignmentReport();
            var behaviours = new List<UniqueBehaviour>();
            foreach (var root in scene.GetRootGameObjects()) behaviours.AddRange(root.GetComponentsInChildren<UniqueBehaviour>(true));

            var seen = new Dictionary<UniqueId, UniqueBehaviour>();
            for (var i = 0; i < behaviours.Count; i++) {
                var behaviour = behaviours[i];
                if (PrefabUtility.IsPartOfPrefabAsset(behaviour)) continue;
                report.Scanned++;

                var id = behaviour.Id;
                if (!id.IsValid) {
                    SetGeneratedId(behaviour, UniqueId.New());
                    report.Assigned++;
                    seen[behaviour.Id] = behaviour;
                    continue;
                }

                UniqueBehaviour first;
                if (!seen.TryGetValue(id, out first)) {
                    seen[id] = behaviour;
                    continue;
                }

                if (!string.IsNullOrEmpty(behaviour.OverrideKey) && behaviour.Id != behaviour.GeneratedId) {
                    report.OverrideConflicts.Add(behaviour.name + " and " + first.name + " share the id '" + id + "'");
                    Debug.LogWarning("'" + behaviour.name + "' and '" + first.name + "' share the readable id '" + id + "'. Change one override.", behaviour);
                    continue;
                }

                SetGeneratedId(behaviour, UniqueId.New());
                report.Regenerated++;
                seen[behaviour.Id] = behaviour;
                Debug.LogWarning("'" + behaviour.name + "' had the same id as '" + first.name + "' (a copy). It was given a new id.", behaviour);
            }
            return report;
        }

        private static void SetGeneratedId(UniqueBehaviour behaviour, UniqueId id) {
            // Through SerializedObject, so the change is undoable and is recorded as a prefab override.
            var serialized = new SerializedObject(behaviour);
            serialized.FindProperty("_uniqueId").FindPropertyRelative("_text").stringValue = id.Text;
            serialized.ApplyModifiedProperties();
        }
    }
}
