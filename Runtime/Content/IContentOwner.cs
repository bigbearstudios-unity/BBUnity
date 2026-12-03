namespace BBUnity.Content {

    /// <summary>
    /// Anything that holds loads and gives them back: a level, a session, a pool, a screen. Every load has one, so there
    /// is always a place that releases it. When its <see cref="Lifetime"/> ends, the service releases everything it holds
    /// and cancels what is still pending.
    /// </summary>
    public interface IContentOwner {

        /// <summary>A readable name for the loaded-assets debugger and the leak report.</summary>
        string Name { get; }

        Lifetime Lifetime { get; }
    }
}
