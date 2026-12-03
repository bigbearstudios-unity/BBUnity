using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BBUnity.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BBUnity.Editor.Core {

    /// <summary>
    /// Clears the <see cref="SettingsSectionScope.EditorOnly"/> sections of a <see cref="BBUnitySettings"/> asset, so the editor's
    /// authoring configuration is not in the data a player build ships. A section field is replaced by a fresh default one and
    /// a section in the list is removed; the Runtime sections and the top-level values are left as they are.
    /// </summary>
    public static class SettingsSectionStripper {

        /// <summary>Strips the asset in place. Returns the number of sections cleared. Use it on a copy unless you mean the real asset.</summary>
        public static int Strip(BBUnitySettings settings) {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            var cleared = 0;

            foreach (var field in typeof(BBUnitySettings).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)) {
                if (!typeof(BBUnitySettingsSection).IsAssignableFrom(field.FieldType)) continue;
                if (BBUnitySettingsSection.ScopeOf(field.FieldType) != SettingsSectionScope.EditorOnly) continue;
                field.SetValue(settings, Activator.CreateInstance(field.FieldType));
                cleared++;
            }

            cleared += settings.Sections.RemoveWhere(section => section != null && BBUnitySettingsSection.ScopeOf(section.GetType()) == SettingsSectionScope.EditorOnly);
            return cleared;
        }

        /// <summary>Every section type that declares no scope. A section must say whether it ships.</summary>
        public static List<Type> SectionsWithoutScope() {
            var missing = new List<Type>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<BBUnitySettingsSection>()) {
                if (type.IsAbstract) continue;
                if (BBUnitySettingsSection.ScopeOf(type) == null) missing.Add(type);
            }
            return missing;
        }
    }

    /// <summary>
    /// Strips the editor-only sections from the settings asset for the duration of a build: it saves a backup, strips and saves
    /// the real asset (a player build reads the asset as it is on disk), and puts the backup back after the build. If the
    /// editor is interrupted mid-build, the backup file is restored the next time the editor loads.
    /// </summary>
    [InitializeOnLoad]
    public sealed class SettingsBuildStrip : IPreprocessBuildWithReport, IPostprocessBuildWithReport {

        private static string BackupPath => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Temp", "BBUnitySettings.backup.json");

        static SettingsBuildStrip() {
            EditorApplication.delayCall += RestoreInterruptedBackup;
        }

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report) {
            var missing = SettingsSectionStripper.SectionsWithoutScope();
            if (missing.Count > 0) {
                throw new BuildFailedException("These settings sections do not declare a scope: " + string.Join(", ", missing.ConvertAll(t => t.Name)) + ". Add [SettingsSection(SettingsSectionScope.Runtime or EditorOnly)].");
            }

            var settings = BBUnitySettings.Load();
            if (settings == null) return;

            Directory.CreateDirectory(Path.GetDirectoryName(BackupPath));
            File.WriteAllText(BackupPath, EditorJsonUtility.ToJson(settings));
            SettingsSectionStripper.Strip(settings);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        public void OnPostprocessBuild(BuildReport report) {
            RestoreInterruptedBackup();
        }

        /// <summary>Restores the settings from the backup file, if one is there, and deletes it.</summary>
        public static void RestoreInterruptedBackup() {
            if (!File.Exists(BackupPath)) return;
            var settings = BBUnitySettings.Load();
            if (settings != null) {
                EditorJsonUtility.FromJsonOverwrite(File.ReadAllText(BackupPath), settings);
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
            }
            File.Delete(BackupPath);
        }
    }
}
