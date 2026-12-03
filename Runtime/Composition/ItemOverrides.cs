using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Composition {

    /// <summary>
    /// Replacing one item by id with another, for a list of overrides held outside the definition that owns the item (a
    /// statistic set's entry replaces an item of the statistic's behaviors). An override is a <see cref="LayerItem"/> with the id of
    /// the item it replaces; the definition's own items are never changed, so every other entity that uses it is unaffected.
    /// </summary>
    public static class ItemOverrides {

        /// <summary>The override for <paramref name="item"/> if there is one of a compatible type, else the item itself.</summary>
        public static T Pick<T>(T item, IReadOnlyList<LayerItem> overrides) where T : LayerItem {
            if (item == null || overrides == null || overrides.Count == 0 || !item.Id.IsValid) return item;
            for (var i = 0; i < overrides.Count; i++) {
                var candidate = overrides[i];
                if (candidate != null && candidate.Id == item.Id && candidate is T) return (T)candidate;
            }
            return item;
        }

        /// <summary>
        /// A copy of an item with its nested items and their ids, to edit as the replacement for the original. Use
        /// <see cref="LayerItem.MarkAsOverride"/> on the result so it takes the original's id.
        /// </summary>
        public static T Copy<T>(T item) where T : LayerItem {
            if (item == null) throw new System.ArgumentNullException(nameof(item));
            var copy = JsonUtility.FromJson(JsonUtility.ToJson(item), item.GetType()) as T;
            if (copy == null) throw new System.InvalidOperationException("'" + item.GetType().Name + "' could not be copied.");
            return copy;
        }

        /// <summary>A copy of <paramref name="original"/> that replaces it: same settings, the original's id, flagged as an override.</summary>
        public static T ReplacementFor<T>(T original) where T : LayerItem {
            var copy = Copy(original);
            copy.MarkAsOverride(original.Id);
            return copy;
        }
    }
}
