namespace BBUnity.Content {

    /// <summary>How much a preload set matters to whatever is starting.</summary>
    public enum PreloadPriority {
        /// <summary>The start waits for every load in the set.</summary>
        Required,
        /// <summary>The set loads in the background and the start goes ahead anyway.</summary>
        Wanted,
    }
}
