using System.IO;

using BBUnity.Diagnostics;
using BBUnity.Diagnostics.Console;
using UnityEditor;

namespace BBUnity.Editor.Diagnostics.Console {

    /// <summary>Finds and creates the project's <see cref="ConsoleIgnoreRules"/> asset.</summary>
    public static class ConsoleRulesAsset {

        public const string Path = "Assets/BBUnity/ConsoleIgnoreRules.asset";

        /// <summary>The project's rules, or null when none exist yet and <paramref name="create"/> is false.</summary>
        public static ConsoleIgnoreRules Load(bool create) {
            var rules = AssetDatabase.LoadAssetAtPath<ConsoleIgnoreRules>(Path);
            if (rules != null || !create) return rules;

            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            rules = UnityEngine.ScriptableObject.CreateInstance<ConsoleIgnoreRules>();
            AssetDatabase.CreateAsset(rules, Path);
            AssetDatabase.SaveAssets();
            return rules;
        }

        /// <summary>Adds a rule to the project's rules (creating the asset when needed) and saves it.</summary>
        public static void Add(IgnoreRule rule) {
            var rules = Load(true);
            Undo.RecordObject(rules, "Add console ignore rule");
            rules.Add(rule);
            EditorUtility.SetDirty(rules);
            AssetDatabase.SaveAssetIfDirty(rules);
        }
    }
}
