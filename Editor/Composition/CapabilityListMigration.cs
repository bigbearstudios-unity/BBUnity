using System;
using System.Collections.Generic;
using BBUnity.Editor.Migrations;
using BBUnity.Entities.Building;
using UnityEditor;

namespace BBUnity.Editor.Composition {

    /// <summary>
    /// Converts each entity definition's old capability list into capability traits (Composable Definitions.md). The
    /// capability assets are untouched; the definition builds the same entity from either form. Safe to run twice.
    /// </summary>
    public sealed class CapabilityListMigration : IMigration {

        private readonly Func<IEnumerable<EntityDefinition>> _definitions;

        public CapabilityListMigration() : this(FindProjectDefinitions) { }

        public CapabilityListMigration(Func<IEnumerable<EntityDefinition>> definitions) {
            _definitions = definitions;
        }

        public string Id => "2.14.capability-lists-to-traits";

        public string Description => "Move each entity definition's capability list into capability traits.";

        public MigrationReport Run(bool dryRun) {
            var report = new MigrationReport(Id, dryRun);
            foreach (var definition in _definitions()) {
                if (definition == null || definition.LegacyCapabilityCount == 0) continue;
                report.Changes.Add(definition.name + ": " + definition.LegacyCapabilityCount + " capabilit" + (definition.LegacyCapabilityCount == 1 ? "y" : "ies"));
                if (dryRun) continue;

                Undo.RecordObject(definition, "Migrate capabilities to traits");
                definition.MigrateCapabilitiesToTraits();
                EditorUtility.SetDirty(definition);
            }
            if (!dryRun && report.Changes.Count > 0) AssetDatabase.SaveAssets();
            return report;
        }

        private static IEnumerable<EntityDefinition> FindProjectDefinitions() {
            foreach (var guid in AssetDatabase.FindAssets("t:EntityDefinition")) {
                var definition = AssetDatabase.LoadAssetAtPath<EntityDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (definition != null) yield return definition;
            }
        }
    }
}
