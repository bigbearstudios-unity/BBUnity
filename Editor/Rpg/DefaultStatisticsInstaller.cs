using System;
using System.Collections.Generic;
using BBUnity.Editor.Identity;
using BBUnity.Editor.Statistics;
using BBUnity.Statistics;
using BBUnity.Tags;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Rpg {

    /// <summary>
    /// Creates the default Health, Poise and Mana statistic definitions and the tags they use. They are ordinary assets: edit,
    /// rename or replace them. Running it again only creates what is missing and never touches an asset that exists, so edits
    /// are safe. The folder is a parameter so a test can install into a temporary one.
    /// </summary>
    public static class DefaultStatisticsInstaller {

        public const string SuggestedFolder = "Assets/BBUnity/Statistics";

        // The names of the assets the installer creates. They are asset names only; no code reads a statistic by them.
        public const string HealthName = "Health";
        public const string PoiseName = "Poise";
        public const string ManaName = "Mana";
        public const string KnockbackResistanceName = "KnockbackResistance";
        public const string StaggeredTagName = "Staggered";
        public const string PoiseImmuneTagName = "PoiseImmune";
        public const string FlinchedTagName = "Flinched";

        /// <summary>What an install made and found.</summary>
        public sealed class Result {
            public ResourceStatisticDefinition Health;
            public ResourceStatisticDefinition Poise;
            public ResourceStatisticDefinition Mana;
            public ValueStatisticDefinition KnockbackResistance;
            public TagDefinition Staggered;
            public TagDefinition PoiseImmune;
            public TagDefinition Flinched;

            /// <summary>The assets this run created; the rest already existed and were left alone.</summary>
            public int Created;
        }

        [MenuItem("BBUnity/In Development/Rpg/Install Default Statistics")]
        private static void InstallFromMenu() {
            var result = Install(SuggestedFolder);

            // The registry and the statistics class are built from the assets just made, so the menu does both: nothing is left to remember.
            var problems = new List<string>();
            DefinitionRegistryBuilder.Rebuild(null, problems);
            foreach (var problem in problems) Debug.LogWarning("Definition registry: " + problem);
            StatisticsClassGenerator.GenerateAndReport();

            Selection.activeObject = result.Health;
            EditorGUIUtility.PingObject(result.Health);
            Debug.Log(result.Created == 0
                ? "Default statistics are already installed in " + SuggestedFolder + "."
                : "Installed " + result.Created + " default statistic asset(s) in " + SuggestedFolder + ".");
        }

        /// <summary>Creates what is missing under <paramref name="root"/> (an asset folder such as <c>Assets/BBUnity/Statistics</c>).</summary>
        public static Result Install(string root) {
            if (string.IsNullOrEmpty(root) || !root.StartsWith("Assets", StringComparison.Ordinal)) throw new ArgumentException("The folder must be inside Assets.", nameof(root));

            var result = new Result();
            EnsureFolder(root);

            var staggered = Create<TagDefinition>(root, StaggeredTagName, result, so => {
                so.FindProperty("_description").stringValue = "Held while Poise is at its minimum.";
                so.FindProperty("_publishOnBus").boolValue = true;
            }, null);
            var immune = Create<TagDefinition>(root, PoiseImmuneTagName, result, so => {
                so.FindProperty("_description").stringValue = "Poise takes no damage while an entity carries this (Poise ignores damage while it is held).";
            }, null);

            var flinched = Create<TagDefinition>(root, FlinchedTagName, result, so => {
                so.FindProperty("_description").stringValue = "Held from a flinch until the state that reacts to it consumes it.";
            }, null);

            result.Flinched = flinched;
            result.Staggered = staggered;
            result.PoiseImmune = immune;

            result.Health = Create<ResourceStatisticDefinition>(root, HealthName, result, null, definition => {
                definition.AddTrait(new StatisticThresholds(
                    new StatisticThreshold("Died", new AtMinimum(), new StatisticThresholdRaiseEvent(), new StatisticThresholdDie())));
            });

            result.Poise = Create<ResourceStatisticDefinition>(root, PoiseName, result, null, definition => {
                definition.AddTrait(new Regenerating(new DelayedRefillEffector(5f)));
                definition.AddTrait(new IgnoresDamageWhile(TagQuery.MustHave(immune)));
                definition.AddTrait(new StatisticThresholds(
                    new StatisticThreshold("Flinched", new AccumulatedChange(30f, 2f), new StatisticThresholdRaiseEvent(), new StatisticThresholdGrantTag(flinched)),
                    new StatisticThreshold("Staggered", new AtMinimum(), new StatisticThresholdGrantTag(staggered))));
            });

            result.Mana = Create<ResourceStatisticDefinition>(root, ManaName, result, null, definition => {
                definition.AddTrait(new Regenerating(new RegenerationEffector(5f, 1f, 2f)));
            });

            // How much of a push the entity shrugs off, 0 (pushed fully) to 1 (not at all): a heavy boss sets it high. Nothing sets it by default.
            result.KnockbackResistance = Create<ValueStatisticDefinition>(root, KnockbackResistanceName, result, null, null);

            AssetDatabase.SaveAssets();
            return result;
        }

        // Loads the asset if it exists; otherwise creates it, fills it in and imports it (which gives it its id).
        private static T Create<T>(string root, string name, Result result, Action<SerializedObject> configure, Action<T> build) where T : ScriptableObject {
            var path = root + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;

            var created = ScriptableObject.CreateInstance<T>();
            created.name = name;
            build?.Invoke(created);
            AssetDatabase.CreateAsset(created, path);

            var serialized = new SerializedObject(created);
            // A definition is named on creation, so it shows a Name of its own rather than relying on the file name.
            var nameProperty = serialized.FindProperty("_name");
            if (nameProperty != null) nameProperty.stringValue = name;
            if (configure != null) configure(serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(created);
            AssetDatabase.ImportAsset(path);
            result.Created++;
            return created;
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
