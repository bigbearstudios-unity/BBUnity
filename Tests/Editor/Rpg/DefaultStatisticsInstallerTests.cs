using System.Collections.Generic;
using BBUnity.Editor.Rpg;
using BBUnity.Statistics;
using BBUnity.Support.Validation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Rpg.Tests {

    public class DefaultStatisticsInstallerTests {

        private string _folder;

        [SetUp]
        public void SetUp() {
            // A folder of its own under Assets, so the test never touches the project's real statistics.
            var guid = AssetDatabase.CreateFolder("Assets", "BBUnityInstallerTest_" + System.Guid.NewGuid().ToString("N"));
            _folder = AssetDatabase.GUIDToAssetPath(guid);
        }

        [TearDown]
        public void TearDown() {
            if (!string.IsNullOrEmpty(_folder)) AssetDatabase.DeleteAsset(_folder);
        }

        [Test]
        public void It_creates_the_default_statistics_and_tags_with_ids() {
            var result = DefaultStatisticsInstaller.Install(_folder);

            Assert.That(result.Created, Is.EqualTo(7));
            Assert.That(result.Health, Is.Not.Null);
            Assert.That(result.Poise, Is.Not.Null);
            Assert.That(result.Mana, Is.Not.Null);
            Assert.That(result.Staggered, Is.Not.Null);
            Assert.That(result.PoiseImmune, Is.Not.Null);
            Assert.That(result.Flinched, Is.Not.Null);
            Assert.That(result.KnockbackResistance, Is.Not.Null);
            Assert.That(result.KnockbackResistance.Id.IsValid, Is.True);
            Assert.That(result.Health.Id.IsValid, Is.True);
            Assert.That(result.Staggered.Id.IsValid, Is.True);
            Assert.That(result.Health.Get<StatisticThresholds>(), Is.Not.Null);
            Assert.That(result.Poise.Get<Regenerating>(), Is.Not.Null);
            Assert.That(result.Mana.Get<Regenerating>(), Is.Not.Null);
        }

        [Test]
        public void The_default_statistics_are_named_on_creation_not_left_to_the_file_name() {
            var result = DefaultStatisticsInstaller.Install(_folder);

            foreach (var statistic in new[] { result.Health, result.Poise, result.Mana }) {
                var typed = new SerializedObject(statistic).FindProperty("_name").stringValue;
                Assert.That(typed, Is.EqualTo(statistic.name));
                Assert.That(typed, Is.Not.Empty);
            }
        }

        [Test]
        public void Poise_grants_the_staggered_tag_it_created() {
            var result = DefaultStatisticsInstaller.Install(_folder);

            var thresholds = result.Poise.Get<StatisticThresholds>();
            var found = false;
            foreach (var threshold in thresholds.Items) {
                foreach (var reaction in threshold.Reactions) {
                    var grant = reaction as StatisticThresholdGrantTag;
                    if (grant != null && grant.Tag == result.Staggered) found = true;
                }
            }
            Assert.That(found, Is.True);
            Assert.That(result.Staggered.PublishOnBus, Is.True);
        }

        [Test]
        public void Poise_grants_the_flinched_tag_and_ignores_damage_while_poise_immune() {
            var result = DefaultStatisticsInstaller.Install(_folder);

            var granted = false;
            foreach (var threshold in result.Poise.Get<StatisticThresholds>().Items) {
                if (threshold.Name != "Flinched") continue;
                foreach (var reaction in threshold.Reactions) {
                    var grant = reaction as StatisticThresholdGrantTag;
                    if (grant != null && grant.Tag == result.Flinched) granted = true;
                }
            }
            Assert.That(granted, Is.True, "Flinched grants its tag");
            Assert.That(result.Poise.Get<IgnoresDamageWhile>().While.All.Tags, Does.Contain(result.PoiseImmune));
        }

        [Test]
        public void Running_it_twice_creates_nothing_new_and_keeps_edits() {
            var first = DefaultStatisticsInstaller.Install(_folder);
            var edited = new SerializedObject(first.Health);
            edited.FindProperty("_baseMaximum").floatValue = 777f;
            edited.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();

            var second = DefaultStatisticsInstaller.Install(_folder);

            Assert.That(second.Created, Is.EqualTo(0));
            Assert.That(second.Health, Is.SameAs(first.Health));
            Assert.That(second.Health.BaseMaximum, Is.EqualTo(777f));
        }

        [Test]
        public void The_only_warning_on_the_defaults_is_the_stub_that_does_nothing_until_death_is_built() {
            var result = DefaultStatisticsInstaller.Install(_folder);

            foreach (var definition in new[] { result.Health, result.Poise, result.Mana }) {
                var issues = new List<ValidationIssue>();
                definition.Validate(issues);
                foreach (var issue in issues) {
                    Assert.That(issue.Severity, Is.Not.EqualTo(ValidationSeverity.Error), issue.Message);
                    if (issue.Severity == ValidationSeverity.Warning) Assert.That(issue.Message, Does.Contain("Die"), issue.Message);
                }
            }
        }

        [Test]
        public void A_folder_outside_assets_is_refused() {
            Assert.Throws<System.ArgumentException>(() => DefaultStatisticsInstaller.Install("Packages/Nope"));
        }
    }
}
