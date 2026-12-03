using System;
using BBUnity.Combat;
using BBUnity.Core;
using BBUnity.Tags;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Combat {

    /// <summary>
    /// Creates the <c>InCombat</c> tag (a counted tag that publishes on the bus, so <c>CombatStarted</c> and <c>CombatEnded</c> are raised) and points the
    /// combat section of the settings at it, with the default five second exit delay. They are ordinary assets: rename or replace them. Running it again
    /// only creates what is missing and never overwrites a tag that is already chosen, so edits are safe.
    /// </summary>
    public static class CombatDefaultsInstaller {

        public const string SuggestedFolder = "Assets/BBUnity/Tags";
        public const string SuggestedSettingsPath = "Assets/Resources/BBUnitySettings.asset";
        public const string InCombatName = "InCombat";

        /// <summary>What an install made and found.</summary>
        public sealed class Result {
            public TagDefinition InCombat;
            public int Created;
            public bool SettingsChanged;
            public string Problem;
        }

        [MenuItem("BBUnity/In Development/Combat/Install Combat Defaults")]
        private static void InstallFromMenu() {
            var result = Install(SuggestedFolder, SuggestedSettingsPath);
            if (result.Problem != null) {
                Debug.LogWarning("Combat defaults: " + result.Problem);
                return;
            }
            Selection.activeObject = result.InCombat;
            EditorGUIUtility.PingObject(result.InCombat);
            Debug.Log(result.Created == 0 && !result.SettingsChanged
                ? "The combat defaults are already installed."
                : "Installed the combat defaults: the InCombat tag in " + SuggestedFolder + " and the combat settings that name it.");
        }

        public static Result Install(string folder, string settingsPath) {
            if (string.IsNullOrEmpty(folder) || !folder.StartsWith("Assets", StringComparison.Ordinal)) throw new ArgumentException("The folder must be inside Assets.", nameof(folder));

            var result = new Result();
            EnsureFolder(folder);

            var settings = AssetDatabase.LoadAssetAtPath<BBUnitySettings>(settingsPath);
            if (settings == null) {
                result.Problem = "There is no BBUnitySettings asset at " + settingsPath + ".";
                return result;
            }

            var path = folder + "/" + InCombatName + ".asset";
            var tag = AssetDatabase.LoadAssetAtPath<TagDefinition>(path);
            if (tag == null) {
                tag = ScriptableObject.CreateInstance<TagDefinition>();
                tag.name = InCombatName;
                AssetDatabase.CreateAsset(tag, path);
                var serialized = new SerializedObject(tag);
                var name = serialized.FindProperty("_name");
                if (name != null) name.stringValue = InCombatName;
                serialized.FindProperty("_description").stringValue = "Held while an entity is in a fight: combat adds it for each hostile opponent and lets go a few seconds after the last hit. Arenas and alerts can add it too.";
                serialized.FindProperty("_publishOnBus").boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(tag);
                AssetDatabase.ImportAsset(path);
                result.Created++;
            }
            result.InCombat = tag;

            var section = settings.GetSection<CombatSettings>();
            if (section == null) {
                section = new CombatSettings();
                section.SetInCombat(tag);
                settings.AddSection(section);
                EditorUtility.SetDirty(settings);
                result.SettingsChanged = true;
            } else if (section.InCombatTag == null) {
                section.SetInCombat(tag, section.InCombatExitSeconds);
                EditorUtility.SetDirty(settings);
                result.SettingsChanged = true;
            }

            AssetDatabase.SaveAssets();
            return result;
        }

        private static void EnsureFolder(string folder) {
            var parent = "Assets";
            var segments = folder.Split('/');
            for (var i = 1; i < segments.Length; i++) {
                var path = parent + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, segments[i]);
                parent = path;
            }
        }
    }
}
