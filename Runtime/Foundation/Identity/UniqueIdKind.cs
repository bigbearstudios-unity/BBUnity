namespace BBUnity.Identity {
    /// <summary>Which form a <see cref="UniqueId"/> is in. The forms never compare equal to one another by accident.</summary>
    public enum UniqueIdKind {
        /// <summary>No id: the default value of the struct.</summary>
        None = 0,

        /// <summary>A generated GUID, a readable key, or an id derived from a parent. Carries its text; can be saved.</summary>
        Saved = 1,

        /// <summary>A 64-bit value for sources that exist only in memory. Never saved: saving it throws.</summary>
        RuntimeOnly = 2,
    }
}
