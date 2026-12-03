using System;
using System.Collections.Generic;
using BBUnity.Support.Validation;
using UnityEngine;

namespace BBUnity.Composition {

    /// <summary>
    /// The base of an item that a child definition can replace or remove: it carries a stable <see cref="ItemId"/> and says
    /// whether it was written to replace an inherited item. Traits are layer items.
    /// <para>
    /// The id is not made in a constructor: Unity builds a saved object with its constructor and then overwrites the fields, so
    /// an item saved before ids existed would get a different id on every load. The container gives an item its id when it is
    /// added (<see cref="TraitList.Add"/>), the editor repairs a missing or duplicated id (<see cref="ItemIds.Repair"/>), and
    /// the layering migration gives existing items theirs.
    /// </para>
    /// </summary>
    [Serializable]
    public abstract class LayerItem {

        [SerializeField, HideInInspector] private ItemId _itemId;
        [SerializeField, HideInInspector] private bool _overridesInherited;

        /// <summary>The permanent id, or the default (no id) for an item saved before ids existed.</summary>
        public ItemId Id => _itemId;

        /// <summary>True if this item was written to replace an inherited item with the same id.</summary>
        public bool OverridesInherited => _overridesInherited;

        /// <summary>Gives the item an id if it has none. Returns true if it made one.</summary>
        public bool EnsureId() {
            if (_itemId.IsValid) return false;
            _itemId = ItemId.New();
            return true;
        }

        /// <summary>Gives the item a new id, for a copy that must not share its original's.</summary>
        public void AssignNewId() {
            _itemId = ItemId.New();
        }

        /// <summary>Gives the item an existing id, to make it replace the item that has it. Use <see cref="MarkAsOverride"/> for that.</summary>
        public void UseId(ItemId id) {
            _itemId = id;
        }

        /// <summary>
        /// Reports what is wrong with the item's own settings (a negative interval, a missing reference). Override it; the base
        /// reports nothing. <see cref="ItemValidator"/> also checks every item for the mistakes an author can make by shape alone.
        /// </summary>
        public virtual void Validate(ItemValidationContext context, List<ValidationIssue> issues) { }

        /// <summary>Makes this item replace the inherited item <paramref name="replaced"/>: it takes its id and is flagged as an override.</summary>
        public void MarkAsOverride(ItemId replaced) {
            _itemId = replaced;
            _overridesInherited = true;
        }
    }

    /// <summary>Where an item lives, for the messages it reports: the asset that holds it and that asset's name.</summary>
    public readonly struct ItemValidationContext {

        public readonly UnityEngine.Object Owner;

        public ItemValidationContext(UnityEngine.Object owner) {
            Owner = owner;
        }

        /// <summary>The owning asset's name, or empty with no owner.</summary>
        public string OwnerName => Owner != null ? Owner.name : string.Empty;
    }

    /// <summary>
    /// An item that holds more layer items (a regeneration trait holds its effectors, a thresholds trait its thresholds), so the
    /// ids of the nested items are repaired and counted with the rest of the definition's.
    /// </summary>
    public interface ILayerContainer {

        /// <summary>Adds the nested items (not the container itself) to <paramref name="items"/>. Skip empty slots.</summary>
        void AddNestedItems(List<LayerItem> items);
    }

    /// <summary>Id repair for a list of layer items.</summary>
    public static class ItemIds {

        /// <summary>How many items have no id or share an earlier item's: what <see cref="Repair"/> would change. Null entries are skipped.</summary>
        public static int CountNeedingRepair(IReadOnlyList<LayerItem> items) {
            var count = 0;
            var seen = new HashSet<ItemId>();
            for (var i = 0; i < items.Count; i++) {
                var item = items[i];
                if (item == null) continue;
                if (!item.Id.IsValid || !seen.Add(item.Id)) count++;
            }
            return count;
        }

        /// <summary>
        /// Every item in the list and, at any depth, in the containers among them (a trait's thresholds, and each threshold's
        /// condition and reactions), flat, so ids are unique across a whole definition.
        /// </summary>
        public static List<LayerItem> Flatten(IReadOnlyList<LayerItem> items) {
            var all = new List<LayerItem>();
            for (var i = 0; i < items.Count; i++) AddWithNested(items[i], all);
            return all;
        }

        private static void AddWithNested(LayerItem item, List<LayerItem> all) {
            if (item == null) return;
            all.Add(item);
            var container = item as ILayerContainer;
            if (container == null) return;
            var nested = new List<LayerItem>();
            container.AddNestedItems(nested);
            for (var i = 0; i < nested.Count; i++) AddWithNested(nested[i], all);
        }

        /// <summary>
        /// Gives every item without an id one, and gives a new id to every item whose id an earlier item in the list already
        /// has (a copy, such as "Duplicate Array Element"). Null entries are skipped. Returns true if anything changed.
        /// </summary>
        public static bool Repair(IReadOnlyList<LayerItem> items) {
            var changed = false;
            var seen = new HashSet<ItemId>();
            for (var i = 0; i < items.Count; i++) {
                var item = items[i];
                if (item == null) continue;
                if (item.EnsureId()) changed = true;
                if (!seen.Add(item.Id)) {
                    item.AssignNewId();
                    seen.Add(item.Id);
                    changed = true;
                }
            }
            return changed;
        }
    }
}
