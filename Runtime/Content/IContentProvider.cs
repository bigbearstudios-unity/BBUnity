using System;

namespace BBUnity.Content {

    /// <summary>
    /// How assets are actually found and loaded (Direct today; Addressables, raw bundles or a store later). The service
    /// counts users, shares loads and decides when to release, so a provider only loads and unloads.
    /// </summary>
    public interface IContentProvider {

        string Name { get; }

        /// <summary>
        /// Starts loading. <paramref name="completed"/> must be called exactly once, now or on a later frame, with the asset or
        /// with null and a reason.
        /// </summary>
        void Load(ContentAddress address, Action<UnityEngine.Object, string> completed);

        /// <summary>Called once when the last user of a loaded asset lets go.</summary>
        void Release(ContentAddress address, UnityEngine.Object asset);
    }
}
