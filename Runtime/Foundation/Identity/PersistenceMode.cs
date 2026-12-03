namespace BBUnity.Identity {
    /// <summary>How much of an object the save keeps (Stable IDs.md).</summary>
    public enum PersistenceMode {
        /// <summary>Nothing is saved for it. It is rebuilt from the scene or the level seed every time.</summary>
        None,

        /// <summary>A placed object that remembers its state (a door that stays open), found again by its id.</summary>
        StateOnly,

        /// <summary>An object that did not come from the scene and must be recreated on load (a dropped pickup).</summary>
        Spawned,
    }
}
