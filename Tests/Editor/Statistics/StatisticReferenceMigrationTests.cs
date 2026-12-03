using System.Collections.Generic;
using System.IO;
using BBUnity.Editor.Migrations;
using NUnit.Framework;

namespace BBUnity.Editor.Statistics.Tests {

    public class StatisticReferenceMigrationTests {

        private const string HealthGuid = "11111111111111111111111111111111";
        private const string PoiseGuid = "22222222222222222222222222222222";
        private const string ManaGuid = "33333333333333333333333333333333";

        private static string Guid(string name) {
            switch (name) {
                case "Health": return HealthGuid;
                case "Poise": return PoiseGuid;
                case "Mana": return ManaGuid;
                default: return null;
            }
        }

        // Trimmed copies of what the game saved: a prefab's attack (damage entries inside a list), a reduction and a magnitude
        // inside the managed references, and the HUD's bar in a scene.
        private const string Prefab =
            "MonoBehaviour:\n" +
            "  m_EditorClassIdentifier: Unity.BBUnityGameplay::BBUnity.Entities.Controllers.StatisticCombatController\n" +
            "  _attacks:\n" +
            "  - _id: BasicAttack\n" +
            "    _damageEntries:\n" +
            "    - _targetStatistic:\n" +
            "        _statisticTypeName: BBUnity.Gameplay.Entities.Controllers.Statistics.Specialized.HealthValue,\n" +
            "          Unity.BBUnity, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null\n" +
            "      _damageValue:\n" +
            "        rid: 1\n" +
            "    - _targetStatistic:\n" +
            "        _statisticTypeName: BBUnity.Gameplay.Entities.Controllers.Statistics.Specialized.PoiseValue,\n" +
            "          Unity.BBUnity, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null\n" +
            "      _damageValue:\n" +
            "        rid: 2\n" +
            "  _reductions:\n" +
            "  - _targetStatistic:\n" +
            "      _statisticTypeName: BBUnity.Gameplay.Entities.Controllers.Statistics.Specialized.HealthValue, Unity.BBUnity\n" +
            "    _reduction:\n" +
            "      rid: 3\n" +
            "  references:\n" +
            "    version: 2\n" +
            "    RefIds:\n" +
            "    - rid: 3\n" +
            "      type: {class: FlatReduction, ns: BBUnity.Combat.Reductions, asm: Unity.BBUnity}\n" +
            "      data:\n" +
            "        _statistic:\n" +
            "          _statisticTypeName: BBUnity.Gameplay.Entities.Controllers.Statistics.Specialized.ManaValue, Unity.BBUnity\n" +
            "    - rid: 4\n" +
            "      type: {class: HealthValue, ns: BBUnity.Gameplay.Entities.Controllers.Statistics.Specialized, asm: Unity.BBUnity}\n" +
            "      data:\n" +
            "        _name: \n" +
            "        _statistic:\n" +
            "          _maximum: 100\n" +
            "          _minimum: 0\n";

        private const string Scene =
            "--- !u!114 &1052\n" +
            "MonoBehaviour:\n" +
            "  m_EditorClassIdentifier: Unity.BBUnity::BBUnity.Gameplay.Controllers.StatisticBar\n" +
            "  _slider: {fileID: 888350275}\n" +
            "  _statistic:\n" +
            "    _statisticTypeName: BBUnity.Gameplay.Entities.Controllers.Statistics.Specialized.HealthValue,\n" +
            "      Unity.BBUnity, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null\n" +
            "--- !u!1 &899617476\n" +
            "GameObject:\n" +
            "  m_Name: Next\n";

        private static string Ref(string guid) {
            return "{fileID: 11400000, guid: " + guid + ", type: 2}";
        }

        [Test]
        public void Damage_entries_point_at_the_definitions_including_a_wrapped_type_name() {
            var result = StatisticYamlRewriter.Rewrite(Prefab, Guid);

            Assert.That(result.Problems, Is.Empty);
            StringAssert.Contains("    - _target: " + Ref(HealthGuid) + "\n      _damageValue:\n        rid: 1\n", result.Text);
            StringAssert.Contains("    - _target: " + Ref(PoiseGuid) + "\n      _damageValue:\n        rid: 2\n", result.Text);
            StringAssert.DoesNotContain("Specialized.PoiseValue", result.Text.Replace("class: HealthValue, ns: BBUnity.Gameplay.Entities.Controllers.Statistics.Specialized", string.Empty));
        }

        [Test]
        public void A_reduction_entry_target_and_a_flat_reductions_statistic_are_both_rewritten_to_their_new_fields() {
            var result = StatisticYamlRewriter.Rewrite(Prefab, Guid);

            StringAssert.Contains("  - _target: " + Ref(HealthGuid) + "\n    _reduction:\n      rid: 3\n", result.Text);
            StringAssert.Contains("        _definition: " + Ref(ManaGuid) + "\n", result.Text);
        }

        [Test]
        public void A_statistic_bar_keeps_its_field_name_and_the_next_object_is_untouched() {
            var result = StatisticYamlRewriter.Rewrite(Scene, Guid);

            Assert.That(result.Problems, Is.Empty);
            StringAssert.Contains("  _slider: {fileID: 888350275}\n  _statistic: " + Ref(HealthGuid) + "\n--- !u!1 &899617476\n", result.Text);
            Assert.That(result.Text, Does.EndWith("GameObject:\n  m_Name: Next\n"));
        }

        [Test]
        public void The_old_entity_statistic_data_with_a_statistic_field_is_not_mistaken_for_a_reference() {
            var result = StatisticYamlRewriter.Rewrite(Prefab, Guid);

            StringAssert.Contains("        _statistic:\n          _maximum: 100\n          _minimum: 0\n", result.Text);
        }

        [Test]
        public void Rewriting_twice_changes_nothing_more() {
            var once = StatisticYamlRewriter.Rewrite(Prefab, Guid);
            var twice = StatisticYamlRewriter.Rewrite(once.Text, Guid);

            Assert.That(twice.Changed, Is.False);
            Assert.That(twice.Text, Is.EqualTo(once.Text));
        }

        [Test]
        public void Windows_line_endings_are_kept() {
            var crlf = Scene.Replace("\n", "\r\n");
            var result = StatisticYamlRewriter.Rewrite(crlf, Guid);

            StringAssert.Contains("  _statistic: " + Ref(HealthGuid) + "\r\n--- !u!1 &899617476\r\n", result.Text);
            Assert.That(result.Text.Replace("\r\n", string.Empty), Does.Not.Contain("\n"));
        }

        [Test]
        public void A_statistic_with_no_definition_is_left_alone_and_reported() {
            var result = StatisticYamlRewriter.Rewrite(Scene, name => null);

            Assert.That(result.Changed, Is.False);
            Assert.That(result.Text, Is.EqualTo(Scene));
            Assert.That(result.Problems.Count, Is.EqualTo(1));
            StringAssert.Contains("Health", result.Problems[0]);
        }

        [Test]
        public void A_reference_owned_by_an_unknown_class_is_left_alone_and_reported() {
            var yaml =
                "MonoBehaviour:\n" +
                "  m_EditorClassIdentifier: Game::Game.SomethingElse\n" +
                "  _statistic:\n" +
                "    _statisticTypeName: A.B.HealthValue, Unity.BBUnity\n";

            var result = StatisticYamlRewriter.Rewrite(yaml, Guid);

            Assert.That(result.Changed, Is.False);
            Assert.That(result.Text, Is.EqualTo(yaml));
            StringAssert.Contains("SomethingElse", result.Problems[0]);
        }

        [Test]
        public void A_statistic_that_is_not_one_of_the_three_is_reported_not_guessed() {
            var yaml =
                "MonoBehaviour:\n" +
                "  m_EditorClassIdentifier: Unity.BBUnity::BBUnity.UI.StatisticBar\n" +
                "  _statistic:\n" +
                "    _statisticTypeName: BBUnity.Statistics.Generic.NamedStaticIntegerValue, Unity.BBUnity\n";

            var result = StatisticYamlRewriter.Rewrite(yaml, Guid);

            Assert.That(result.Changed, Is.False);
            StringAssert.Contains("NamedStaticInteger", result.Problems[0]);
        }

        // ---- The migration over files ---------------------------------------------------------------------------------

        private string _folder;

        [SetUp]
        public void SetUp() {
            _folder = Path.Combine(Path.GetTempPath(), "bbunity-stat-migration-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void TearDown() {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private string Write(string name, string text) {
            var path = Path.Combine(_folder, name);
            File.WriteAllText(path, text);
            return path;
        }

        private StatisticReferenceMigration Make(params string[] files) {
            return new StatisticReferenceMigration(() => files, Guid);
        }

        [Test]
        public void A_dry_run_reports_what_it_would_change_and_writes_nothing() {
            var prefab = Write("Player.prefab", Prefab);
            var scene = Write("Gameplay.unity", Scene);

            var report = Make(prefab, scene).Run(true);

            Assert.That(report.Succeeded, Is.True, string.Join("\n", report.Errors));
            Assert.That(report.Changes.Count, Is.EqualTo(5));
            Assert.That(File.ReadAllText(prefab), Is.EqualTo(Prefab));
            Assert.That(File.ReadAllText(scene), Is.EqualTo(Scene));
        }

        [Test]
        public void Applying_rewrites_the_files_and_a_second_run_finds_nothing() {
            var prefab = Write("Player.prefab", Prefab);
            var scene = Write("Gameplay.unity", Scene);
            var migration = Make(prefab, scene);

            var first = migration.Run(false);
            var second = migration.Run(false);

            Assert.That(first.Succeeded, Is.True, string.Join("\n", first.Errors));
            Assert.That(first.Changes.Count, Is.EqualTo(5));
            StringAssert.Contains("_target: " + Ref(HealthGuid), File.ReadAllText(prefab));
            StringAssert.Contains("_statistic: " + Ref(HealthGuid), File.ReadAllText(scene));
            Assert.That(second.Changes, Is.Empty);
            Assert.That(second.Succeeded, Is.True);
        }

        [Test]
        public void A_file_with_no_old_reference_is_not_touched() {
            var text = "MonoBehaviour:\n  _statistic: {fileID: 11400000, guid: " + HealthGuid + ", type: 2}\n";
            var path = Write("Clean.asset", text);

            var report = Make(path).Run(false);

            Assert.That(report.Changes, Is.Empty);
            Assert.That(File.ReadAllText(path), Is.EqualTo(text));
        }

        [Test]
        public void A_problem_is_an_error_so_the_service_does_not_record_the_migration() {
            var path = Write("Odd.unity", Scene);

            var report = new StatisticReferenceMigration(() => new[] { path }, name => null).Run(false);

            Assert.That(report.Succeeded, Is.False);
            Assert.That(File.ReadAllText(path), Is.EqualTo(Scene));
        }

        [Test]
        public void The_migration_is_found_by_the_service() {
            var found = MigrationService.FindAll().ConvertAll(migration => migration.Id);
            Assert.That(found, Does.Contain("4.6.statistic-references"));
        }
    }
}
