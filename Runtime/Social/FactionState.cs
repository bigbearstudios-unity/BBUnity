using System;
using System.Collections.Generic;

namespace BBUnity.Social {

    /// <summary>
    /// The sides an entity belongs to, on its <see cref="Entities.EntityModel"/>. It starts as the factions of the entity's
    /// <see cref="Faction"/> traits. <see cref="Override"/> replaces them at run time (a charmed enemy changes side) and
    /// <see cref="ClearOverride"/> puts the original back. <see cref="Added"/> and <see cref="Removed"/> fire for each faction
    /// that joins or leaves the effective set, which is how the entity query keeps its index current.
    /// </summary>
    public sealed class FactionState {

        private readonly List<FactionDefinition> _original = new List<FactionDefinition>();
        private readonly List<FactionDefinition> _effective = new List<FactionDefinition>();
        private bool _overridden;

        public FactionState(IEnumerable<FactionDefinition> original = null) {
            if (original == null) return;
            foreach (var faction in original) {
                if (faction != null && !_original.Contains(faction)) _original.Add(faction);
            }
            _effective.AddRange(_original);
        }

        public event Action<FactionDefinition> Added;

        public event Action<FactionDefinition> Removed;

        /// <summary>The sides the entity is on now.</summary>
        public IReadOnlyList<FactionDefinition> Factions => _effective;

        public bool IsOverridden => _overridden;

        public bool Has(FactionDefinition faction) {
            return faction != null && _effective.Contains(faction);
        }

        /// <summary>Replaces the entity's sides with these (none at all is allowed: a deserter).</summary>
        public void Override(params FactionDefinition[] factions) {
            _overridden = true;
            Apply(factions);
        }

        /// <summary>Puts back the sides the entity started with.</summary>
        public void ClearOverride() {
            if (!_overridden) return;
            _overridden = false;
            Apply(_original);
        }

        private void Apply(IEnumerable<FactionDefinition> wanted) {
            var next = new List<FactionDefinition>();
            foreach (var faction in wanted) {
                if (faction != null && !next.Contains(faction)) next.Add(faction);
            }

            var left = new List<FactionDefinition>();
            foreach (var faction in _effective) {
                if (!next.Contains(faction)) left.Add(faction);
            }
            var joined = new List<FactionDefinition>();
            foreach (var faction in next) {
                if (!_effective.Contains(faction)) joined.Add(faction);
            }

            _effective.Clear();
            _effective.AddRange(next);
            foreach (var faction in left) Removed?.Invoke(faction);
            foreach (var faction in joined) Added?.Invoke(faction);
        }
    }
}
