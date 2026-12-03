using System.Collections.Generic;
using System.IO;
using BBUnity.Editor.Migrations;
using NUnit.Framework;

namespace BBUnity.Editor.Composition.Tests {

    public class NameMigrationTests {

        // Trimmed copies of what a definition saves.
        private const string Named =
            "MonoBehaviour:\n" +
            "  m_EditorClassIdentifier: Unity.BBUnity::BBUnity.Statistics.ResourceStatisticDefinition\n" +
            "  _uniqueId:\n" +
            "    _text: 52972695947b4befabbf55d1aca54196\n" +
            "  _nameText:\n" +
            "    _textId: 1a2b3c4d\n" +
            "    _sourceText: Health\n" +
            "    _note: \n" +
            "    _maxLength: 0\n" +
            "  _traits:\n" +
            "    _traits: []\n";

        private const string Unnamed =
            "MonoBehaviour:\n" +
            "  _nameText:\n" +
            "    _textId: \n" +
            "    _sourceText: \n" +
            "    _note: \n" +
            "    _maxLength: 0\n" +
            "  _traits:\n";

        [Test]
        public void The_old_source_text_is_copied_into_Name_and_the_text_id_is_kept() {
            var result = NameYamlRewriter.Rewrite(Named);

            Assert.That(result.Changed, Is.True);
            Assert.That(result.Text, Does.Contain("  _name: Health\n  _nameText:\n    _textId: 1a2b3c4d\n    _sourceText: Health\n"));
        }

        [Test]
        public void An_empty_name_text_changes_nothing() {
            var result = NameYamlRewriter.Rewrite(Unnamed);

            Assert.That(result.Changed, Is.False);
            Assert.That(result.Text, Is.EqualTo(Unnamed));
        }

        [Test]
        public void Running_twice_changes_nothing_the_second_time() {
            var once = NameYamlRewriter.Rewrite(Named).Text;

            var twice = NameYamlRewriter.Rewrite(once);

            Assert.That(twice.Changed, Is.False);
            Assert.That(twice.Text, Is.EqualTo(once));
        }

        [Test]
        public void A_name_that_is_already_set_is_not_overwritten() {
            var yaml = Named.Replace("  _nameText:", "  _name: Vitality\n  _nameText:");

            Assert.That(NameYamlRewriter.Rewrite(yaml).Changed, Is.False);
        }

        [Test]
        public void A_wrapped_long_name_is_copied_whole() {
            var yaml = Named.Replace("    _sourceText: Health\n", "    _sourceText: A very long name\n      that wraps\n");

            Assert.That(NameYamlRewriter.Rewrite(yaml).Text, Does.Contain("  _name: A very long name that wraps\n"));
        }

        [Test]
        public void Each_object_in_a_file_is_handled_on_its_own() {
            var yaml = "%YAML 1.1\n--- !u!114 &11400000\n" + Named + "--- !u!114 &11400001\n" + Unnamed;

            var result = NameYamlRewriter.Rewrite(yaml);

            Assert.That(result.Changes.Count, Is.EqualTo(1));
            Assert.That(result.Text, Does.Contain("--- !u!114 &11400001\nMonoBehaviour:\n  _nameText:"));
        }

        [Test]
        public void Windows_line_endings_are_kept() {
            var result = NameYamlRewriter.Rewrite(Named.Replace("\n", "\r\n"));

            Assert.That(result.Text, Does.Contain("  _name: Health\r\n  _nameText:\r\n"));
            Assert.That(result.Text, Does.Not.Contain("\r\r"));
        }

        [Test]
        public void The_migration_rewrites_the_file_and_a_dry_run_does_not() {
            var folder = Path.Combine(Path.GetTempPath(), "bbunity-name-migration-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try {
                var path = Path.Combine(folder, "Health.asset");
                File.WriteAllText(path, Named);
                var migration = new NameMigration(() => new List<string> { path });

                var dry = migration.Run(true);
                Assert.That(dry.Changes.Count, Is.EqualTo(1));
                Assert.That(File.ReadAllText(path), Is.EqualTo(Named));

                var applied = migration.Run(false);
                Assert.That(applied.Errors, Is.Empty);
                Assert.That(File.ReadAllText(path), Does.Contain("  _name: Health\n"));
                Assert.That(migration.Run(false).Changes, Is.Empty);
            }
            finally {
                Directory.Delete(folder, true);
            }
        }
    }
}
