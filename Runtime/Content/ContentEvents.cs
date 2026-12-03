using BBUnity.Events;

namespace BBUnity.Content {

    /// <summary>Published on the game bus when a load fails, once per failed load (not per user of it).</summary>
    public readonly struct ContentLoadFailed : IGameEvent {

        public ContentLoadFailed(string asset, string error) {
            Asset = asset;
            Error = error;
        }

        /// <summary>The key, or the name of the direct object.</summary>
        public string Asset { get; }

        public string Error { get; }
    }
}
