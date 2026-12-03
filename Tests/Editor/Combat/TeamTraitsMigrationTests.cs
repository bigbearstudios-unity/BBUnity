using BBUnity.Combat;
using BBUnity.Core;
using BBUnity.Entities.Building;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Combat.Tests {

    public class TeamTraitsMigrationTests {

        private const string Root = "Assets/BBUnity Team Migration Test";
        private const string Teams = Root + "/Teams";
        private const string Entities = Root + "/Entities";
        private const string SettingsPath = Root + "/Settings.asset";

        [SetUp]
        public void SetUp() {
            TearDown();
            AssetDatabase.CreateFolder("Assets", "BBUnity Team Migration Test");
            AssetDatabase.CreateFolder(Root, "Entities");
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<BBUnitySettings>(), SettingsPath);
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<EntityDefinition>(), Entities + "/Enemy.asset");
        }

        [TearDown]
        public void TearDown() {
            if (AssetDatabase.IsValidFolder(Root)) AssetDatabase.DeleteAsset(Root);
        }

        private static TeamTraitsMigration Migration() { return new TeamTraitsMigration(Teams, Entities, SettingsPath); }

        [Test]
        public void A_dry_run_reports_the_changes_and_creates_nothing() {
            var report = Migration().Run(true);

            Assert.That(report.Succeeded, Is.True);
            Assert.That(report.Changes.Count, Is.GreaterThan(0));
            Assert.That(AssetDatabase.IsValidFolder(Teams), Is.False);
            Assert.That(AssetDatabase.LoadAssetAtPath<BBUnitySettings>(SettingsPath).GetSection<CombatSettings>(), Is.Null);
            Assert.That(AssetDatabase.LoadAssetAtPath<EntityDefinition>(Entities + "/Player.asset"), Is.Null);
        }

        [Test]
        public void Applying_makes_the_teams_the_rules_the_settings_section_and_the_entity_traits() {
            var report = Migration().Run(false);

            Assert.That(report.Succeeded, Is.True, string.Join("\n", report.Errors));
            var player = AssetDatabase.LoadAssetAtPath<TeamDefinition>(Teams + "/Player.asset");
            var undead = AssetDatabase.LoadAssetAtPath<TeamDefinition>(Teams + "/Undead.asset");
            var environment = AssetDatabase.LoadAssetAtPath<TeamDefinition>(Teams + "/Environment.asset");
            var rules = AssetDatabase.LoadAssetAtPath<TeamRulesDefinition>(Teams + "/TeamRules.asset");
            Assert.That(player, Is.Not.Null);
            Assert.That(undead, Is.Not.Null);
            Assert.That(environment, Is.Not.Null);
            Assert.That(rules, Is.Not.Null);

            var section = AssetDatabase.LoadAssetAtPath<BBUnitySettings>(SettingsPath).GetSection<CombatSettings>();
            Assert.That(section, Is.Not.Null);
            Assert.That(section.TeamRules, Is.SameAs(rules));

            Assert.That(AssetDatabase.LoadAssetAtPath<EntityDefinition>(Entities + "/Enemy.asset").Get<IHasTeam>().Team, Is.SameAs(undead));
            Assert.That(AssetDatabase.LoadAssetAtPath<EntityDefinition>(Entities + "/Player.asset").Get<IHasTeam>().Team, Is.SameAs(player));

            var built = TeamRules.Build(new[] { rules });
            Assert.That(built.Get(environment, player), Is.EqualTo(Relation.Hostile));
            Assert.That(built.Get(player, undead), Is.EqualTo(Relation.Hostile));
            Assert.That(built.Get(undead, undead), Is.EqualTo(Relation.Friendly));
        }

        [Test]
        public void Running_it_twice_changes_nothing_the_second_time() {
            Migration().Run(false);

            var second = Migration().Run(false);

            Assert.That(second.Succeeded, Is.True);
            Assert.That(second.Changes.Count, Is.EqualTo(0), string.Join("\n", second.Changes));
        }

        [Test]
        public void An_entity_that_already_has_a_team_keeps_it() {
            var other = ScriptableObject.CreateInstance<TeamDefinition>();
            other.name = "Wolves";
            AssetDatabase.CreateFolder(Root, "Teams");
            AssetDatabase.CreateAsset(other, Teams + "/Wolves.asset");
            var enemy = AssetDatabase.LoadAssetAtPath<EntityDefinition>(Entities + "/Enemy.asset");
            enemy.AddTrait(new Team(other));
            EditorUtility.SetDirty(enemy);

            Migration().Run(false);

            Assert.That(AssetDatabase.LoadAssetAtPath<EntityDefinition>(Entities + "/Enemy.asset").Get<IHasTeam>().Team, Is.SameAs(other));
        }
    }
}
