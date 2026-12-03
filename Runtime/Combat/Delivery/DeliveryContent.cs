using BBUnity.Content;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// Loads the prefabs a delivery spawns through <c>Game.Content</c>, held by one owner for the session (so they stay loaded while combat uses them).
    /// A prefab that is not loaded yet (a keyed reference that was not preloaded) is reported and skipped, never waited for mid-swing.
    /// </summary>
    public static class DeliveryContent {

        private static readonly BBUnity.Diagnostics.LogChannel Channel = new BBUnity.Diagnostics.LogChannel("Combat");

        private sealed class Holder {
            public ContentOwner Owner;
        }

        private static ContentOwner OwnerFor(GameSession session) {
            var holder = session.Get<Holder>();
            if (holder == null) {
                holder = new Holder { Owner = Game.Content.CreateOwner("Combat delivery", session.Lifetime) };
                session.Register(holder);
            }
            return holder.Owner;
        }

        /// <summary>The loaded prefab, or false (with a warning) when the reference is empty or not loaded.</summary>
        public static bool TryLoad(AssetRef<GameObject> reference, out GameObject prefab) {
            prefab = null;
            if (!reference.HasValue || !Game.HasSession) return false;

            // Once loaded it is found without making another load for every use.
            if (Game.Content.TryGet(reference, out prefab)) return prefab != null;

            var handle = reference.LoadAsync(OwnerFor(Game.Session));
            if (handle.Status == ContentStatus.Loaded) {
                prefab = handle.Asset;
                return prefab != null;
            }

            Game.Log.Warning(Channel, "A delivery prefab is not loaded ({0}); preload it so combat does not wait for it.", handle.Status);
            return false;
        }
    }
}
