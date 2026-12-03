using System;
using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Editor.Migrations;
using UnityEditor;

namespace BBUnity.Editor.Composition {

    /// <summary>
    /// Gives the traits of every existing definition, and the items nested in them, a stable id, and repairs a duplicated one,
    /// so a child definition can replace or remove them. Items saved before ids existed have none, and an id is only kept once
    /// it is saved. Safe to run twice: the second run finds every item with an id.
    /// </summary>
    public abstract class ItemIdMigrationBase : IMigration {

        private readonly Func<IEnumerable<TraitedDefinition>> _definitions;

        protected ItemIdMigrationBase(Func<IEnumerable<TraitedDefinition>> definitions) {
            _definitions = definitions ?? FindProjectDefinitions;
        }

        public abstract string Id { get; }

        public abstract string Description { get; }

        public MigrationReport Run(bool dryRun) {
            var report = new MigrationReport(Id, dryRun);
            foreach (var definition in _definitions()) {
                if (definition == null) continue;
                var needing = definition.CountItemsNeedingIds();
                if (needing == 0) continue;

                report.Changes.Add(definition.name + ": " + needing + " item(s) without an id or sharing one");
                if (dryRun) continue;

                Undo.RecordObject(definition, "Give items ids");
                definition.EnsureItemIds();
                EditorUtility.SetDirty(definition);
            }
            if (!dryRun && report.Changes.Count > 0) AssetDatabase.SaveAssets();
            return report;
        }

        private static IEnumerable<TraitedDefinition> FindProjectDefinitions() {
            foreach (var guid in AssetDatabase.FindAssets("t:TraitedDefinition")) {
                var definition = AssetDatabase.LoadAssetAtPath<TraitedDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (definition != null) yield return definition;
            }
        }
    }

    /// <summary>4.9: gives the traits of every definition a stable id.</summary>
    public sealed class ItemIdMigration : ItemIdMigrationBase {

        public ItemIdMigration() : base(null) { }

        public ItemIdMigration(Func<IEnumerable<TraitedDefinition>> definitions) : base(definitions) { }

        public override string Id => "4.9.item-ids";

        public override string Description => "Give the traits of every definition a stable id so child definitions can override them.";
    }

    /// <summary>4.10: the same for items nested in a trait (regeneration effectors, thresholds), which 4.9 did not number.</summary>
    public sealed class NestedItemIdMigration : ItemIdMigrationBase {

        public NestedItemIdMigration() : base(null) { }

        public NestedItemIdMigration(Func<IEnumerable<TraitedDefinition>> definitions) : base(definitions) { }

        public override string Id => "4.10.nested-item-ids";

        public override string Description => "Give the effectors and thresholds inside a statistic's traits a stable id so a set can override one.";
    }
}

namespace BBUnity.Editor.Composition {

    /// <summary>4.10, second half: the same for the conditions and reactions inside a threshold.</summary>
    public sealed class ConditionItemIdMigration : ItemIdMigrationBase {

        public ConditionItemIdMigration() : base(null) { }

        public ConditionItemIdMigration(System.Func<System.Collections.Generic.IEnumerable<BBUnity.Composition.TraitedDefinition>> definitions) : base(definitions) { }

        public override string Id => "4.10.condition-item-ids";

        public override string Description => "Give the conditions and reactions inside a statistic's thresholds a stable id.";
    }
}
