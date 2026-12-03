using System;

namespace BBUnity.Content {

    /// <summary>
    /// The provider for assets that are plain references in the build: the load completes at once with the reference's
    /// direct object, and releasing does nothing (the build owns the asset). The service still counts users, so a missing
    /// release shows up in the Direct mode as well.
    /// </summary>
    public sealed class DirectContentProvider : IContentProvider {

        public string Name => "Direct";

        public void Load(ContentAddress address, Action<UnityEngine.Object, string> completed) {
            if (address.Direct == null) {
                completed(null, "The reference has no direct object ('" + address + "'); a key needs a provider that loads by key.");
                return;
            }

            completed(address.Direct, null);
        }

        public void Release(ContentAddress address, UnityEngine.Object asset) { }
    }
}
