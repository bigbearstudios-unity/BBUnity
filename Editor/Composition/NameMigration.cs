using System;
using System.Collections.Generic;
using System.IO;
using BBUnity.Editor.Migrations;
using UnityEditor;

namespace BBUnity.Editor.Composition {

    /// <summary>
    /// 4.8: copies each definition's old name (the source text of its <c>_nameText</c>) into the new plain <c>Name</c>, in every
    /// asset of the project. The translation's text id stays where it is, so existing translations keep their keys. It edits
    /// the saved text (see <see cref="NameYamlRewriter"/>), so close open scenes first and commit before applying. Safe to run
    /// twice.
    /// </summary>
    public sealed class NameMigration : IMigration {

        private readonly Func<IEnumerable<string>> _files;

        public NameMigration() : this(FindProjectFiles) { }

        public NameMigration(Func<IEnumerable<string>> files) {
            _files = files;
        }

        public string Id => "4.8.definition-names";

        public string Description => "Copy each definition's old name text into its new Name field. Close open scenes first.";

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
                if (text.IndexOf("_nameText:", StringComparison.Ordinal) < 0) continue;

                var result = NameYamlRewriter.Rewrite(text);
                foreach (var change in result.Changes) report.Changes.Add(path + " " + change);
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
            foreach (var path in Directory.EnumerateFiles("Assets", "*.asset", SearchOption.AllDirectories)) {
                yield return path.Replace('\\', '/');
            }
        }
    }
}
