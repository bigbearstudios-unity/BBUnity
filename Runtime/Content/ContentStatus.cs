namespace BBUnity.Content {

    /// <summary>Where one load stands. <see cref="Released"/> also covers a load cancelled before it finished.</summary>
    public enum ContentStatus {
        Pending,
        Loaded,
        Failed,
        Released,
    }
}
