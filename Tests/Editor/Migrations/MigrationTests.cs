using System.Collections.Generic;
using System.IO;
using BBUnity.Editor.Migrations;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Editor.Migrations.Tests {

    [BBUnityMovedFrom("Old.Space", "Old.Assembly", "OldWidget")]
    public class MovedWidget { }

    public class MigrationTests {

        // Outside Assets, so Unity never tries to import the sample text.
        private static readonly string Folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/__MigrationTests")).Replace('\\', '/');
        private string _assetPath;
        private MigrationRecordAsset _record;

        private const string Yaml = "%YAML 1.1\n--- !u!114 &11400000\nMonoBehaviour:\n  references:\n    RefIds:\n    - rid: 1\n      type: {class: OldWidget, ns: Old.Space, asm: Old.Assembly}\n      data:\n        x: 1\n    - rid: 2\n      type: {class: Untouched, ns: Some.Space, asm: Some.Assembly}\n";

        [SetUp]
        public void SetUp() {
            Directory.CreateDirectory(Folder);
            _assetPath = Folder + "/sample.asset";
            File.WriteAllText(_assetPath, Yaml);
            _record = ScriptableObject.CreateInstance<MigrationRecordAsset>();
        }

        [TearDown]
        public void TearDown() {
            Object.DestroyImmediate(_record);
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
        }

        private static List<MovedTypeEntry> Moves() {
            return MovedTypeEntry.From(typeof(MovedWidget));
        }

        private MovedTypeMigration Migration() {
            return new MovedTypeMigration(Moves(), new[] { Folder });
        }

        // ---- the rewriter ----

        [Test]
        public void The_entry_for_a_moved_type_holds_its_old_and_new_serialized_names() {
            var entry = Moves()[0];
            Assert.That(entry.OldNamespace, Is.EqualTo("Old.Space"));
            Assert.That(entry.OldAssembly, Is.EqualTo("Old.Assembly"));
            Assert.That(entry.OldName, Is.EqualTo("OldWidget"));
            Assert.That(entry.NewNamespace, Is.EqualTo("BBUnity.Editor.Migrations.Tests"));
            Assert.That(entry.NewName, Is.EqualTo("MovedWidget"));
        }

        [Test]
        public void The_rewriter_changes_only_the_moved_type() {
            int count;
            var result = MovedTypeRewriter.Rewrite(Yaml, Moves(), out count);
            Assert.That(count, Is.EqualTo(1));
            Assert.That(result, Does.Contain("{class: MovedWidget, ns: BBUnity.Editor.Migrations.Tests, asm: " + typeof(MovedWidget).Assembly.GetName().Name + "}"));
            Assert.That(result, Does.Contain("{class: Untouched, ns: Some.Space, asm: Some.Assembly}"));
            Assert.That(result, Does.Not.Contain("OldWidget"));
        }

        [Test]
        public void The_rewriter_also_reads_a_type_reference_that_Unity_wrapped_onto_two_lines() {
            const string wrapped = "    - rid: 1\n      type: {class: OldWidget, ns: Old.Space,\n        asm: Old.Assembly}\n      data: \n";
            int count;
            var result = MovedTypeRewriter.Rewrite(wrapped, Moves(), out count);
            Assert.That(count, Is.EqualTo(1));
            Assert.That(result, Does.Not.Contain("OldWidget"));
        }

        [Test]
        public void Rewriting_twice_changes_nothing_the_second_time() {
            int count;
            var once = MovedTypeRewriter.Rewrite(Yaml, Moves(), out count);
            var twice = MovedTypeRewriter.Rewrite(once, Moves(), out count);
            Assert.That(count, Is.EqualTo(0));
            Assert.That(twice, Is.EqualTo(once));
        }

        // ---- the moved-type migration ----

        [Test]
        public void A_dry_run_reports_the_change_and_leaves_the_file_alone() {
            var report = new MigrationService(_record, false).DryRun(Migration());
            Assert.That(report.DryRun, Is.True);
            Assert.That(report.Changes.Count, Is.EqualTo(1));
            Assert.That(report.Changes[0], Does.Contain("sample.asset"));
            Assert.That(File.ReadAllText(_assetPath), Is.EqualTo(Yaml));
            Assert.That(_record.Entries.Count, Is.EqualTo(0));
        }

        [Test]
        public void Applying_rewrites_the_asset_and_records_the_run() {
            var service = new MigrationService(_record, false);
            var migration = Migration();

            var report = service.Apply(migration);

            Assert.That(report.Succeeded, Is.True);
            Assert.That(report.Changes.Count, Is.EqualTo(1));
            Assert.That(File.ReadAllText(_assetPath), Does.Contain("class: MovedWidget"));
            Assert.That(service.HasRun(migration), Is.True);
            Assert.That(_record.Entries[0].Id, Is.EqualTo(migration.Id));
            Assert.That(_record.Entries[0].ChangeCount, Is.EqualTo(1));
        }

        [Test]
        public void A_second_apply_is_skipped() {
            var service = new MigrationService(_record, false);
            service.Apply(Migration());
            var again = service.Apply(Migration());
            Assert.That(again.SkippedAlreadyApplied, Is.True);
            Assert.That(again.Changes, Is.Empty);
            Assert.That(_record.Entries.Count, Is.EqualTo(1));
        }

        [Test]
        public void Pending_lists_only_migrations_that_have_not_run() {
            var service = new MigrationService(_record, false);
            var migration = Migration();
            Assert.That(service.Pending(new IMigration[] { migration }).Count, Is.EqualTo(1));
            service.Apply(migration);
            Assert.That(service.Pending(new IMigration[] { migration }), Is.Empty);
        }

        [Test]
        public void The_migration_id_changes_when_the_move_table_changes() {
            var empty = new MovedTypeMigration(new List<MovedTypeEntry>(), new[] { Folder });
            Assert.That(Migration().Id, Is.Not.EqualTo(empty.Id));
            Assert.That(Migration().Id, Is.EqualTo(Migration().Id));
        }

        [Test]
        public void Files_that_are_not_text_serialized_assets_are_ignored() {
            File.WriteAllText(Folder + "/binary.asset", "not yaml {class: OldWidget, ns: Old.Space, asm: Old.Assembly}");
            var report = new MigrationService(_record, false).DryRun(Migration());
            Assert.That(report.Changes.Count, Is.EqualTo(1));
        }

        // ---- the service ----

        private sealed class SampleMigration : IMigration {
            public int AppliedCount;
            public string Id => "test.sample";
            public string Description => "sample";

            public MigrationReport Run(bool dryRun) {
                var report = new MigrationReport(Id, dryRun);
                report.Changes.Add("one change");
                if (!dryRun) AppliedCount++;
                return report;
            }
        }

        private sealed class ThrowingMigration : IMigration {
            public string Id => "test.throws";
            public string Description => "throws";
            public MigrationReport Run(bool dryRun) { throw new System.InvalidOperationException("broken"); }
        }

        private sealed class FailingMigration : IMigration {
            public string Id => "test.fails";
            public string Description => "fails";
            public MigrationReport Run(bool dryRun) {
                var report = new MigrationReport(Id, dryRun);
                report.Errors.Add("could not do it");
                return report;
            }
        }

        [Test]
        public void A_dry_run_does_not_apply_or_record() {
            var service = new MigrationService(_record, false);
            var sample = new SampleMigration();
            service.DryRun(sample);
            Assert.That(sample.AppliedCount, Is.EqualTo(0));
            Assert.That(service.HasRun(sample), Is.False);
        }

        [Test]
        public void A_migration_runs_once_even_if_applied_twice() {
            var service = new MigrationService(_record, false);
            var sample = new SampleMigration();
            service.Apply(sample);
            service.Apply(sample);
            Assert.That(sample.AppliedCount, Is.EqualTo(1));
        }

        [Test]
        public void A_migration_that_reports_errors_or_throws_is_not_recorded() {
            var service = new MigrationService(_record, false);
            Assert.That(service.Apply(new FailingMigration()).Succeeded, Is.False);
            Assert.That(service.HasRun(new FailingMigration()), Is.False);

            UnityEngine.TestTools.LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("broken"));
            var report = service.Apply(new ThrowingMigration());
            Assert.That(report.Succeeded, Is.False);
            Assert.That(report.Errors[0], Does.Contain("broken"));
            Assert.That(service.HasRun(new ThrowingMigration()), Is.False);
        }

        [Test]
        public void The_summary_says_whether_it_was_a_dry_run() {
            var service = new MigrationService(_record, false);
            Assert.That(service.DryRun(new SampleMigration()).Summary, Does.Contain("would change 1"));
            Assert.That(service.Apply(new SampleMigration()).Summary, Does.Contain("changed 1"));
        }

        [Test]
        public void FindAll_includes_the_moved_type_migration_and_leaves_out_test_migrations() {
            var all = MigrationService.FindAll();
            Assert.That(all.Exists(m => m is MovedTypeMigration), Is.True);
            Assert.That(all.Exists(m => m.Id == "test.sample"), Is.False);
        }
    }
}
