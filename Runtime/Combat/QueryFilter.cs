using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>What a spatial query may find: which layers, whether triggers count, and one object to leave out (the asker).</summary>
    public readonly struct QueryFilter {

        public QueryFilter(LayerMask layers, bool includeTriggers = false, GameObject ignore = null) {
            Layers = layers;
            IncludeTriggers = includeTriggers;
            Ignore = ignore;
        }

        public LayerMask Layers { get; }

        public bool IncludeTriggers { get; }

        /// <summary>An object the query never returns, usually the one asking.</summary>
        public GameObject Ignore { get; }

        /// <summary>Every layer, no triggers, nothing ignored.</summary>
        public static QueryFilter Everything => new QueryFilter(~0);

        /// <summary>Whether a query answering from a list (the null dimension) may return this object.</summary>
        public bool Allows(GameObject candidate) {
            if (candidate == null || candidate == Ignore) { return false; }
            return (Layers.value & (1 << candidate.layer)) != 0;
        }
    }
}
