using System;
using System.Collections.Generic;
using BBUnity.Composition;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Composition {

    /// <summary>How a trait relates to the definition's parent, as the inspector shows it.</summary>
    public enum TraitLayerState {
        /// <summary>The definition's own trait; the parent has nothing with its id.</summary>
        Own,
        /// <summary>Comes from the parent unchanged.</summary>
        Inherited,
        /// <summary>The parent's trait is replaced by one of the definition's own.</summary>
        Overridden,
        /// <summary>The parent's trait is dropped by this definition.</summary>
        Removed
    }

    /// <summary>
    /// One line of the layer view. <see cref="Inherited"/> is the parent's trait (null for an own trait);
    /// <see cref="Own"/> is the definition's own trait (the replacement of an overridden one, or an own one; null otherwise).
    /// </summary>
    public sealed class TraitLayerRow {

        public readonly TraitLayerState State;
        public readonly Trait Inherited;
        public readonly Trait Own;

        public TraitLayerRow(TraitLayerState state, Trait inherited, Trait own) {
            State = state;
            Inherited = inherited;
            Own = own;
        }

        /// <summary>The trait whose settings the row shows: the replacement when overridden, else whichever there is.</summary>
        public Trait Shown => Own ?? Inherited;
    }

    /// <summary>
    /// What the inspector of a definition with a parent shows and does, as plain logic so it can be tested: the rows (each trait
    /// as own, inherited, overridden or removed) and the four actions on them. The inspector only draws the rows and calls these.
    /// </summary>
    public static class TraitLayers {

        /// <summary>The rows for a definition: the parent's resolved traits first (as inherited, overridden or removed), then the definition's own.</summary>
        public static List<TraitLayerRow> Build(TraitedDefinition definition) {
            var rows = new List<TraitLayerRow>();
            if (definition == null) return rows;

            var parent = definition.Parent;
            var overriddenIds = new HashSet<ItemId>();
            if (parent != null && parent.GetType() == definition.GetType() && parent != definition) {
                foreach (var inherited in parent.Traits) {
                    if (!inherited.Id.IsValid) {
                        rows.Add(new TraitLayerRow(TraitLayerState.Inherited, inherited, null));
                        continue;
                    }
                    var replacement = FindOverride(definition, inherited.Id);
                    if (replacement != null) {
                        overriddenIds.Add(inherited.Id);
                        rows.Add(new TraitLayerRow(TraitLayerState.Overridden, inherited, replacement));
                    } else if (IsRemoved(definition, inherited.Id)) {
                        rows.Add(new TraitLayerRow(TraitLayerState.Removed, inherited, null));
                    } else {
                        rows.Add(new TraitLayerRow(TraitLayerState.Inherited, inherited, null));
                    }
                }
            }

            foreach (var own in definition.OwnTraits) {
                if (own == null) continue;
                if (own.OverridesInherited && overriddenIds.Contains(own.Id)) continue;
                rows.Add(new TraitLayerRow(TraitLayerState.Own, null, own));
            }
            return rows;
        }

        /// <summary>Copies the inherited trait into the definition as its own replacement. It keeps the trait's id and settings, so it can then be edited.</summary>
        public static Trait Override(TraitedDefinition definition, Trait inherited) {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (inherited == null) throw new ArgumentNullException(nameof(inherited));
            var copy = Copy(inherited);
            Record(definition, "Override trait");
            definition.OverrideTrait(inherited, copy);
            Changed(definition);
            return copy;
        }

        /// <summary>Drops the definition's replacement, so the parent's trait applies again.</summary>
        public static void RevertToParent(TraitedDefinition definition, Trait replacement) {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            Record(definition, "Revert trait to parent");
            definition.RemoveTrait(replacement);
            Changed(definition);
        }

        /// <summary>Drops the parent's trait from this definition (the parent keeps it).</summary>
        public static void RemoveInherited(TraitedDefinition definition, Trait inherited) {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            Record(definition, "Remove inherited trait");
            definition.RemoveInheritedTrait(inherited);
            Changed(definition);
        }

        /// <summary>Takes back a trait removed with <see cref="RemoveInherited"/>.</summary>
        public static void RestoreInherited(TraitedDefinition definition, Trait inherited) {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            Record(definition, "Restore inherited trait");
            definition.RestoreInheritedTrait(inherited);
            Changed(definition);
        }

        /// <summary>A deep copy of a trait, nested items included, with the same ids.</summary>
        public static Trait Copy(Trait trait) {
            return ItemOverrides.Copy(trait);
        }

        private static Trait FindOverride(TraitedDefinition definition, ItemId id) {
            foreach (var own in definition.OwnTraits) {
                if (own != null && own.OverridesInherited && own.Id == id) return own;
            }
            return null;
        }

        private static bool IsRemoved(TraitedDefinition definition, ItemId id) {
            for (var i = 0; i < definition.RemovedTraits.Count; i++) {
                if (definition.RemovedTraits[i] == id) return true;
            }
            return false;
        }

        private static void Record(UnityEngine.Object target, string label) {
            Undo.RecordObject(target, label);
        }

        private static void Changed(UnityEngine.Object target) {
            EditorUtility.SetDirty(target);
        }
    }
}
