using System;
using System.Collections.Generic;

namespace BBUnity.Composition {

    /// <summary>What is wrong with a layered definition's chain or lists.</summary>
    public enum LayerProblemKind {
        /// <summary>A parent chain that leads back to itself. The chain is cut where it repeats.</summary>
        Cycle,
        /// <summary>A parent chain longer than <see cref="LayerResolver.MaxParents"/>. Only the nearest parents apply.</summary>
        TooDeep,
        /// <summary>An item flagged as an override whose id no parent item has. It is still added.</summary>
        OverrideHasNothingToReplace,
        /// <summary>An id in a removed list that no parent item has.</summary>
        RemovedItemMissing,
        /// <summary>Two items in one layer share an id. The first is used.</summary>
        DuplicateKey,
        /// <summary>An id that one layer both removes and lists. The list wins.</summary>
        RemovedAndListed
    }

    /// <summary>One problem found while resolving: what kind, which layer, and which key it concerns (null for a whole chain).</summary>
    public readonly struct LayerProblem {

        public readonly LayerProblemKind Kind;
        public readonly object Owner;
        public readonly object Key;

        public LayerProblem(LayerProblemKind kind, object owner, object key) {
            Kind = kind;
            Owner = owner;
            Key = key;
        }
    }

    /// <summary>The resolved items of a layered definition, and the problems found on the way.</summary>
    public sealed class LayerResolution<TItem> {

        public readonly List<TItem> Items = new List<TItem>();
        public readonly List<LayerProblem> Problems = new List<LayerProblem>();
    }

    /// <summary>
    /// Layering: a definition names a parent, and each layer adds items, replaces a parent's item (the same key) or removes one.
    /// The rules, applied from the root parent down to the definition itself:
    /// <list type="number">
    /// <item>an item whose key a lower layer's item has <b>replaces</b> it, in that item's place;</item>
    /// <item>an item with a new key is <b>added</b> after the existing ones;</item>
    /// <item>a key in a layer's removed list <b>drops</b> the item with it (before that layer's own items apply);</item>
    /// <item>an item with no key (the default value) is always added and can never be replaced.</item>
    /// </list>
    /// It works on any owner and item type through delegates, so traits (keyed by <see cref="ItemId"/>) and statistic set entries
    /// (keyed by the statistic) share it. A type that never removes passes null for <c>removedOf</c>: its layers only add and replace. A chain is resolved when needed and then cached by its owner; nothing walks parents
    /// while the game runs.
    /// </summary>
    public static class LayerResolver {

        /// <summary>The longest parent chain: a definition may have up to this many parents above it.</summary>
        public const int MaxParents = 8;

        private sealed class ReferenceComparer : IEqualityComparer<object> {
            public new bool Equals(object x, object y) { return ReferenceEquals(x, y); }
            public int GetHashCode(object obj) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj); }
        }

        public static LayerResolution<TItem> Resolve<TOwner, TItem, TKey>(
            TOwner owner,
            Func<TOwner, TOwner> parentOf,
            Func<TOwner, IEnumerable<TItem>> itemsOf,
            Func<TOwner, IEnumerable<TKey>> removedOf,
            Func<TItem, TKey> keyOf,
            Func<TItem, bool> claimsToOverride = null) where TOwner : class where TItem : class {

            var result = new LayerResolution<TItem>();

            var chain = new List<TOwner>();
            var visited = new HashSet<object>(new ReferenceComparer());
            for (var layer = owner; layer != null; layer = parentOf(layer)) {
                if (!visited.Add(layer)) {
                    result.Problems.Add(new LayerProblem(LayerProblemKind.Cycle, owner, null));
                    break;
                }
                if (chain.Count > MaxParents) {
                    result.Problems.Add(new LayerProblem(LayerProblemKind.TooDeep, owner, null));
                    break;
                }
                chain.Add(layer);
            }

            var indexOf = new Dictionary<TKey, int>();
            var slots = new List<TItem>();

            for (var i = chain.Count - 1; i >= 0; i--) {
                var layer = chain[i];

                var removedHere = new HashSet<TKey>();
                foreach (var key in removedOf != null ? removedOf(layer) : Array.Empty<TKey>()) {
                    if (IsNone(key)) continue;
                    removedHere.Add(key);
                    int index;
                    if (!indexOf.TryGetValue(key, out index) || slots[index] == null) {
                        result.Problems.Add(new LayerProblem(LayerProblemKind.RemovedItemMissing, layer, key));
                        continue;
                    }
                    slots[index] = null;
                    indexOf.Remove(key);
                }

                var seenHere = new HashSet<TKey>();
                foreach (var item in itemsOf(layer)) {
                    if (item == null) continue;
                    var key = keyOf(item);
                    if (IsNone(key)) {
                        slots.Add(item);
                        continue;
                    }
                    if (!seenHere.Add(key)) {
                        result.Problems.Add(new LayerProblem(LayerProblemKind.DuplicateKey, layer, key));
                        continue;
                    }
                    if (removedHere.Contains(key)) result.Problems.Add(new LayerProblem(LayerProblemKind.RemovedAndListed, layer, key));

                    int existing;
                    if (indexOf.TryGetValue(key, out existing)) {
                        slots[existing] = item;
                    } else {
                        if (claimsToOverride != null && claimsToOverride(item)) {
                            result.Problems.Add(new LayerProblem(LayerProblemKind.OverrideHasNothingToReplace, layer, key));
                        }
                        indexOf[key] = slots.Count;
                        slots.Add(item);
                    }
                }
            }

            foreach (var item in slots) {
                if (item != null) result.Items.Add(item);
            }
            return result;
        }

        private static bool IsNone<TKey>(TKey key) {
            return EqualityComparer<TKey>.Default.Equals(key, default(TKey));
        }
    }
}
