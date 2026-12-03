using BBUnity.Combat;
using BBUnity.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Combat.Tests {

    public class CombatDefaultsInstallerTests {

        private const string Root = "Assets/BBUnity Combat Defaults Test";
        private const string Tags = Root + "/Tags";
        private const string SettingsPath = Root + "/Settings.asset";

        [SetUp]
        public void SetUp() {
            TearDown();
            AssetDatabase.CreateFolder("Assets", "BBUnity Combat Defaults Test");
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<BBUnitySettings>(), SettingsPath);
        }

        [TearDown]
        public void TearDown() {
            if (AssetDatabase.IsValidFolder(Root)) AssetDatabase.DeleteAsset(Root);
        }

        private static CombatSettings Section() { return AssetDatabase.LoadAssetAtPath<BBUnitySettings>(SettingsPath).GetSection<CombatSettings>(); }

        [Test]
        public void It_creates_a_bus_publishing_in_combat_tag_with_an_id_and_names_it_in_the_settings() {
            var result = CombatDefaultsInstaller.Install(Tags, SettingsPath);

            Assert.That(result.Problem, Is.Null);
            Assert.That(result.Created, Is.EqualTo(1));
            Assert.That(result.InCombat.Id.IsValid, Is.True);
            Assert.That(result.InCombat.PublishOnBus, Is.True);
            Assert.That(Section().InCombatTag, Is.EqualTo(result.InCombat));
            Assert.That(Section().InCombatExitSeconds, Is.EqualTo(5f));
        }

        [Test]
        public void Running_it_again_creates_nothing_and_keeps_a_tag_that_was_chosen() {
            var first = CombatDefaultsInstaller.Install(Tags, SettingsPath);
            var again = CombatDefaultsInstaller.Install(Tags, SettingsPath);

            Assert.That(again.Created, Is.EqualTo(0));
            Assert.That(again.SettingsChanged, Is.False);
            Assert.That(again.InCombat, Is.EqualTo(first.InCombat));
        }

        [Test]
        public void Without_a_settings_asset_it_reports_the_problem_and_creates_nothing() {
            var result = CombatDefaultsInstaller.Install(Tags, Root + "/Missing.asset");

            Assert.That(result.Problem, Does.Contain("BBUnitySettings"));
            Assert.That(result.Created, Is.EqualTo(0));
        }
    }
}
