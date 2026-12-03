using System;
using System.Collections.Generic;
using BBUnity.Identity;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Identity {

    /// <summary>
    /// Builds the generated <see cref="DefinitionRegistryAsset"/>: every definition asset that has an id
    /// (<see cref="IIdentified"/>), with its source, in id order so the file only changes when the content does.
    /// </summary>
    public static class DefinitionRegistryBuilder {

        public const string DefaultAssetPath = "Assets/Generated/DefinitionRegistry.asset";

        /// <summary>The source of a definition: the pack in its readable id (<c>shadowcrypt.iron_sword</c>), or the base game.</summary>
        public static string SourceOf(IIdentified definition) {
            return definition.Id.Pack ?? DefinitionRegistry.BaseSource;
        }

        /// <summary>The registry entries for the given objects, ordered by id. Objects without an id, or with the same id as an earlier one, are reported in <paramref name="problems"/> and left out.</summary>
        public static List<DefinitionRegistryAsset.Entry> Collect(IEnumerable<ScriptableObject> assets, List<string> problems) {
            var identified = new List<KeyValuePair<string, ScriptableObject>>();
            var seen = new Dictionary<string, ScriptableObject>(StringComparer.Ordinal);
            foreach (var asset in assets) {
                var definition = asset as IIdentified;
                if (definition == null) continue;
                var id = definition.Id;
                if (!id.IsPersistent) {
                    problems?.Add("'" + asset.name + "' has no id.");
                    continue;
                }
                ScriptableObject first;
                if (seen.TryGetValue(id.Text, out first)) {
                    problems?.Add("'" + asset.name + "' has the same id as '" + first.name + "' (" + id.Text + ").");
                    continue;
                }
                seen.Add(id.Text, asset);
                identified.Add(new KeyValuePair<string, ScriptableObject>(id.Text, asset));
            }
            identified.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));

            var entries = new List<DefinitionRegistryAsset.Entry>(identified.Count);
            foreach (var pair in identified) entries.Add(new DefinitionRegistryAsset.Entry { Definition = pair.Value, Source = SourceOf((IIdentified)pair.Value) });
            return entries;
        }

        /// <summary>Every project asset whose type implements <see cref="IIdentified"/>.</summary>
        public static List<ScriptableObject> FindDefinitionAssets() {
            var result = new List<ScriptableObject>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<IIdentified>()) {
                if (type.IsAbstract || !typeof(ScriptableObject).IsAssignableFrom(type)) continue;
                foreach (var guid in AssetDatabase.FindAssets("t:" + type.Name)) {
                    var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                    if (asset != null && asset.GetType() == type && !result.Contains(asset)) result.Add(asset);
                }
            }
            return result;
        }

        [MenuItem("BBUnity/In Development/Identity/Rebuild Definition Registry")]
        public static void RebuildFromMenu() {
            var problems = new List<string>();
            var asset = Rebuild(null, problems);
            foreach (var problem in problems) Debug.LogWarning("Definition registry: " + problem);
            Debug.Log("Definition registry rebuilt: " + asset.Entries.Count + " definitions (" + AssetDatabase.GetAssetPath(asset) + ").", asset);
        }

        /// <summary>Rebuilds the registry asset (the existing one, or a new one at the default path) and saves it.</summary>
        public static DefinitionRegistryAsset Rebuild(IEnumerable<ScriptableObject> assets, List<string> problems) {
            var asset = FindOrCreateAsset();
            asset.SetEntries(Collect(assets ?? FindDefinitionAssets(), problems));
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        private static DefinitionRegistryAsset FindOrCreateAsset() {
            foreach (var guid in AssetDatabase.FindAssets("t:DefinitionRegistryAsset")) {
                var existing = AssetDatabase.LoadAssetAtPath<DefinitionRegistryAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (existing != null) return existing;
            }
            if (!AssetDatabase.IsValidFolder("Assets/Generated")) AssetDatabase.CreateFolder("Assets", "Generated");
            var created = ScriptableObject.CreateInstance<DefinitionRegistryAsset>();
            AssetDatabase.CreateAsset(created, DefaultAssetPath);
            return created;
        }
    }
}
