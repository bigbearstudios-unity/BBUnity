using System;
using System.Collections.Generic;
using System.IO;
using BBUnity.Editor.Migrations;
using UnityEditor;

namespace BBUnity.Editor.Statistics {

    /// <summary>
    /// 4.6 round B: rewrites the old statistic type references (a damage entry's and a reduction's target, a reduction's or a
    /// magnitude's statistic, a <c>StatisticBar</c>'s statistic) into references to the statistic definition assets, in every
    /// scene, prefab and asset of the project. The type names map to the definitions by name (<c>HealthValue</c> to the
    /// definition called <c>Health</c>), so run <c>BBUnity &gt; Rpg &gt; Install Default Statistics</c> first. It edits the saved
    /// text (see <see cref="StatisticYamlRewriter"/>), so close open scenes first, and commit before applying (source control is
    /// the undo). Safe to run twice: the second run finds no old reference.
    /// </summary>
    public sealed class StatisticReferenceMigration : IMigration {

        private static readonly string[] Extensions = { ".prefab", ".asset", ".unity" };

        private readonly Func<IEnumerable<string>> _files;
        private readonly Func<string, string> _findGuid;

        public StatisticReferenceMigration() : this(FindProjectFiles, FindDefinitionGuid) { }

        public StatisticReferenceMigration(Func<IEnumerable<string>> files, Func<string, string> findGuid) {
            _files = files;
            _findGuid = findGuid;
        }

        public string Id => "4.6.statistic-references";

        public string Description => "Rewrite the old statistic type references on damage entries, reductions, magnitudes and statistic bars into statistic definition references. Close open scenes first.";

        public MigrationReport Run(bool dryRun) {
            var report = new MigrationReport(Id, dryRun);
            foreach (var path in _files()) {
                string text;
                try {
                    text = File.ReadAllText(path);
                }
                catch (IOException exception) {
                    report.Errors.Add(path + ": could not be read (" + exception.Message + ").");
                    continue;
                }
                if (text.IndexOf("_statisticTypeName", StringComparison.Ordinal) < 0) continue;

                var result = StatisticYamlRewriter.Rewrite(text, _findGuid);
                foreach (var change in result.Changes) report.Changes.Add(path + " " + change);
                foreach (var problem in result.Problems) report.Errors.Add(path + " " + problem);
                if (dryRun || !result.Changed) continue;

                try {
                    File.WriteAllText(path, result.Text);
                }
                catch (IOException exception) {
                    report.Errors.Add(path + ": could not be written (" + exception.Message + ").");
                    continue;
                }
                if (path.StartsWith("Assets/", StringComparison.Ordinal) || path.StartsWith("Packages/", StringComparison.Ordinal)) {
                    AssetDatabase.ImportAsset(path);
                }
            }
            return report;
        }

        private static IEnumerable<string> FindProjectFiles() {
            foreach (var path in Directory.EnumerateFiles("Assets", "*", SearchOption.AllDirectories)) {
                foreach (var extension in Extensions) {
                    if (path.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) {
                        yield return path.Replace('\\', '/');
                        break;
                    }
                }
            }
        }

        private static string FindDefinitionGuid(string name) {
            foreach (var guid in AssetDatabase.FindAssets("t:ResourceStatisticDefinition " + name)) {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == name) return guid;
            }
            return null;
        }
    }
}
