using System;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Composition {

    /// <summary>
    /// A list of traits. It is a wrapper class (not a bare list) so one property drawer can show it with the type picker
    /// and offer only the traits the owning definition accepts.
    /// </summary>
    [Serializable]
    public sealed class TraitList {

        [SerializeReference] private List<Trait> _traits = new List<Trait>();

        public IReadOnlyList<Trait> Items => _traits;

        public int Count => _traits.Count;

        public void Add(Trait trait) {
            if (trait == null) throw new ArgumentNullException(nameof(trait));
            _traits.Add(trait);
            EnsureIds();
        }

        /// <summary>
        /// Gives every trait, and every item nested in a trait, an id if it has none, and a new id to a copy that shares an earlier one's. Returns true if anything
        /// changed. See <see cref="ItemIds.Repair"/>.
        /// </summary>
        public bool EnsureIds() {
            return ItemIds.Repair(ItemIds.Flatten(_traits));
        }

        /// <summary>How many traits and nested items have no id or share one.</summary>
        public int CountNeedingIds() {
            return ItemIds.CountNeedingRepair(ItemIds.Flatten(_traits));
        }

        public bool Remove(Trait trait) {
            return _traits.Remove(trait);
        }

        public void Clear() {
            _traits.Clear();
        }
    }
}
