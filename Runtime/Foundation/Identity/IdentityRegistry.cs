using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Identity {
    /// <summary>
    /// Finds any loaded <see cref="IIdentified"/> object by its id (a session service, <c>Game.Session.Identities</c>).
    /// It knows only what is loaded; the state of unloaded objects stays in the save, keyed by id. An unknown id
    /// returns nothing and never throws. A second object with an id that is already registered is refused and
    /// reported as an error naming both. Not thread safe.
    /// </summary>
    public sealed class IdentityRegistry {

        // The registry scene components register with. Foundation cannot reach the Game facade (it is in Core), so the
        // GameSession sets this to Game.Session.Identities when it starts and clears it when it ends.
        public static IdentityRegistry Current { get; set; }

        private readonly Dictionary<UniqueId, IIdentified> _entries = new Dictionary<UniqueId, IIdentified>();

        public int Count => _entries.Count;

        /// <summary>
        /// Registers the object under its id (saved or runtime-only; a runtime-only id never equals a saved one).
        /// Returns false (and logs an error naming both objects) if another object holds the id, and false for a
        /// blank id. Registering the same object twice is harmless.
        /// </summary>
        public bool Register(IIdentified identified) {
            if (identified == null) return false;
            var id = identified.Id;
            if (!id.IsValid) return false;

            IIdentified existing;
            if (_entries.TryGetValue(id, out existing)) {
                if (IsAlive(existing)) {
                    if (ReferenceEquals(existing, identified)) return true;
                    Diagnostics.FailureHook.Error("Duplicate id '" + id + "': " + Describe(existing) + " and " + Describe(identified) + ". The second one is not registered.");
                    return false;
                }
            }
            _entries[id] = identified;
            return true;
        }

        /// <summary>Removes the object, if it is the one registered under its id.</summary>
        public bool Unregister(IIdentified identified) {
            if (identified == null) return false;
            IIdentified existing;
            if (!_entries.TryGetValue(identified.Id, out existing) || !ReferenceEquals(existing, identified)) return false;
            return _entries.Remove(identified.Id);
        }

        /// <summary>The loaded object with this id, or null. A destroyed object counts as not loaded.</summary>
        public IIdentified Find(UniqueId id) {
            IIdentified found;
            if (!_entries.TryGetValue(id, out found)) return null;
            if (IsAlive(found)) return found;
            _entries.Remove(id);
            return null;
        }

        public T Find<T>(UniqueId id) where T : class, IIdentified {
            return Find(id) as T;
        }

        public bool TryFind(UniqueId id, out IIdentified identified) {
            identified = Find(id);
            return identified != null;
        }

        public bool Contains(UniqueId id) {
            return Find(id) != null;
        }

        public void Clear() {
            _entries.Clear();
        }

        private static bool IsAlive(IIdentified identified) {
            // A destroyed Unity object still has a C# reference; its overloaded null check is how to tell.
            var unityObject = identified as Object;
            return !ReferenceEquals(unityObject, null) ? unityObject != null : identified != null;
        }

        internal static string Describe(IIdentified identified) {
            var unityObject = identified as Object;
            if (!ReferenceEquals(unityObject, null) && unityObject != null) return "'" + unityObject.name + "' (" + unityObject.GetType().Name + ")";
            return identified.ToString();
        }
    }
}
