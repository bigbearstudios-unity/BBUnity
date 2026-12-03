using System;
using UnityEngine;

namespace BBUnity.Composition {

    /// <summary>
    /// The permanent, hidden id of one item in a definition's list (a trait, later a behavior). A child definition replaces or
    /// removes a parent's item by this id, so an override survives the item being renamed or the list being reordered. It is
    /// made once when the item is created and never shown to the developer (the editor shows the item's label).
    /// <para>The default value is "no id": an item saved before ids existed. A migration and the editor give it one.</para>
    /// </summary>
    [Serializable]
    public struct ItemId : IEquatable<ItemId> {

        [SerializeField] private string _value;

        /// <summary>A new id: sixteen lowercase hex characters.</summary>
        public static ItemId New() {
            return new ItemId { _value = Guid.NewGuid().ToString("N").Substring(0, 16) };
        }

        public bool IsValid => !string.IsNullOrEmpty(_value);

        public bool Equals(ItemId other) {
            return string.Equals(_value, other._value, StringComparison.Ordinal);
        }

        public override bool Equals(object obj) {
            return obj is ItemId && Equals((ItemId)obj);
        }

        public override int GetHashCode() {
            return _value == null ? 0 : _value.GetHashCode();
        }

        public static bool operator ==(ItemId left, ItemId right) { return left.Equals(right); }

        public static bool operator !=(ItemId left, ItemId right) { return !left.Equals(right); }

        public override string ToString() {
            return _value ?? string.Empty;
        }
    }
}
