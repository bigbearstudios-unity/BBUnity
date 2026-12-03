using System;
using BBUnity.Combat;
using BBUnity.Core;
using BBUnity.Entities.Building;
using BBUnity.Editor.Migrations;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Combat {

    /// <summary>
    /// Puts the game on teams (Todos 5.6): creates the Player, Undead and Environment teams and a team rules asset (an Environment hazard is
    /// hostile to both), adds a combat section to the project settings that points at the rules, gives the Enemy entity definition the Undead
    /// team and the Player entity definition the Player team (creating the Player definition when the project has none: the Player prefab
    /// still needs an Entity component that points at it). Safe to run twice: whatever exists is left alone.
    /// </summary>
    public sealed class TeamTraitsMigration : IMigration {

        public const string DefaultTeamsFolder = "Assets/BBUnity/Teams";
        public const string DefaultEntitiesFolder = "Assets/Gameplay/Scriptable Objects/Entities";
        public const string DefaultSettingsPath = "Assets/Resources/BBUnitySettings.asset";

        private readonly string _teamsFolder;
        private readonly string _entitiesFolder;
        private readonly string _settingsPath;

        public TeamTraitsMigration() : this(DefaultTeamsFolder, DefaultEntitiesFolder, DefaultSettingsPath) { }

        public TeamTraitsMigration(string teamsFolder, string entitiesFolder, string settingsPath) {
            _teamsFolder = teamsFolder;
            _entitiesFolder = entitiesFolder;
            _settingsPath = settingsPath;
        }

        public string Id => "5.6.team-traits";

        public string Description => "Create the Player, Undead and Environment teams and the team rules, add the combat settings, and put the Player and Enemy entity definitions on their teams.";

        public MigrationReport Run(bool dryRun) {
            var report = new MigrationReport(Id, dryRun);

            var player = FindOrCreate<TeamDefinition>(_teamsFolder, "Player", dryRun, report);
            var undead = FindOrCreate<TeamDefinition>(_teamsFolder, "Undead", dryRun, report);
            var environment = FindOrCreate<TeamDefinition>(_teamsFolder, "Environment", dryRun, report);

            var rules = AssetDatabase.LoadAssetAtPath<TeamRulesDefinition>(_teamsFolder + "/TeamRules.asset");
            if (rules == null) {
                report.Changes.Add("create " + _teamsFolder + "/TeamRules.asset (the Environment is hostile to the Player and the Undead; teams are friendly to themselves).");
                if (!dryRun) {
                    rules = ScriptableObject.CreateInstance<TeamRulesDefinition>();
                    rules.AddTeam(player);
                    rules.AddTeam(undead);
                    rules.AddTeam(environment);
                    rules.SetRow(environment, player, Relation.Hostile);
                    rules.SetRow(environment, undead, Relation.Hostile);
                    EnsureFolder(_teamsFolder);
                    AssetDatabase.CreateAsset(rules, _teamsFolder + "/TeamRules.asset");
                }
            }

            AddSettings(rules, dryRun, report);

            GiveTeam(_entitiesFolder + "/Enemy.asset", undead, "Undead", false, dryRun, report);
            GiveTeam(_entitiesFolder + "/Player.asset", player, "Player", true, dryRun, report);

            if (!dryRun) AssetDatabase.SaveAssets();
            return report;
        }

        private void AddSettings(TeamRulesDefinition rules, bool dryRun, MigrationReport report) {
            var settings = AssetDatabase.LoadAssetAtPath<BBUnitySettings>(_settingsPath);
            if (settings == null) {
                report.Errors.Add("No BBUnitySettings asset at " + _settingsPath + ".");
                return;
            }

            var section = settings.GetSection<CombatSettings>();
            if (section == null) {
                report.Changes.Add("add the combat section to " + _settingsPath + " pointing at the team rules (friendly fire off).");
                if (dryRun) return;
                section = new CombatSettings();
                section.SetTeamRules(rules);
                settings.AddSection(section);
                EditorUtility.SetDirty(settings);
            } else if (section.TeamRules == null && rules != null) {
                report.Changes.Add("point the combat section's team rules at " + _teamsFolder + "/TeamRules.asset.");
                if (dryRun) return;
                section.SetTeamRules(rules);
                EditorUtility.SetDirty(settings);
            }
        }

        private void GiveTeam(string path, TeamDefinition team, string teamName, bool createIfMissing, bool dryRun, MigrationReport report) {
            var definition = AssetDatabase.LoadAssetAtPath<EntityDefinition>(path);
            if (definition == null) {
                if (!createIfMissing) {
                    report.Changes.Add("note: no entity definition at " + path + ", so it was not put on the " + teamName + " team.");
                    return;
                }
                report.Changes.Add("create " + path + " on the " + teamName + " team (it has no statistics yet; give the " + teamName + " prefab an Entity component that points at it).");
                if (dryRun) return;
                EnsureFolder(_entitiesFolder);
                definition = ScriptableObject.CreateInstance<EntityDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            } else if (definition.Get<IHasTeam>() != null) {
                return;
            } else {
                report.Changes.Add(path + ": add the " + teamName + " team.");
                if (dryRun) return;
            }

            definition.AddTrait(new Team(team));
            EditorUtility.SetDirty(definition);
            AssetDatabase.ImportAsset(path);
        }

        private static T FindOrCreate<T>(string folder, string name, bool dryRun, MigrationReport report) where T : ScriptableObject {
            var path = folder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;

            report.Changes.Add("create " + path + ".");
            if (dryRun) return null;
            EnsureFolder(folder);
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            AssetDatabase.CreateAsset(asset, path);
            EditorUtility.SetDirty(asset);
            AssetDatabase.ImportAsset(path);
            return asset;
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
