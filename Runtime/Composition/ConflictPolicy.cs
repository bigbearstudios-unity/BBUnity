namespace BBUnity.Composition {
    /// <summary>What happens when a contributed entry has the same key as an entry that is already there.</summary>
    public enum ConflictPolicy {
        /// <summary>Keep both. The default for lists and weighted tables, where two entries with one key are allowed.</summary>
        Append,

        /// <summary>The later entry takes the earlier one's place.</summary>
        Replace,

        /// <summary>The conflict is a validation error and the later entry is left out.</summary>
        Error,
    }
}
