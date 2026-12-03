using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Identity;
using BBUnity.Support.Validation;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>
    /// A shared list of statistics with their base values and ranges, for "Goblin stats" or "Player stats". An entity lists
    /// the sets it uses; several entities share one set. This is the combatant's old statistics list, extracted.
    /// <para>
    /// A set can name a <b>parent</b> set. Its entries are then the parent's with this set's applied on top
    /// (<see cref="LayerResolver"/>): an entry for a statistic the parent also lists replaces it (a Skeleton Brute set lists Health
    /// with a bigger maximum) and an entry for a new statistic is added. A set only adds: it never drops a statistic of its parent, so a
    /// child is always at least its parent (a set that should not have it needs a more basic parent). <see cref="Entries"/> is the result; <see cref="OwnEntries"/> is only what this set lists itself.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "StatisticSet_", menuName = "BBUnity/Statistics/Statistic Set Definition")]
    public sealed class StatisticSetDefinition : NamedDefinition, IValidatable {

        [SerializeField, TextArea] private string _description;

        [SerializeField, Tooltip("A set to inherit from. Its entries apply first; this set adds to them or replaces them.")]
        private StatisticSetDefinition _parent;

        [SerializeField] private List<StatisticEntry> _entries = new List<StatisticEntry>();

        // Every set's cache is dropped when any one changes, so a child never serves a stale answer about its parent.
        private static int s_epoch;

        [System.NonSerialized] private List<StatisticEntry> _resolved;
        [System.NonSerialized] private int _resolvedEpoch;

        public string Description => _description;

        /// <summary>The set to inherit from, or null.</summary>
        public StatisticSetDefinition Parent => _parent;

        /// <summary>What this set lists itself, without its parents'.</summary>
        public IReadOnlyList<StatisticEntry> OwnEntries => _entries;

        /// <summary>The entries to use: the parents' with this set's own applied on top. The same list as <see cref="OwnEntries"/> when there is no parent.</summary>
        public IReadOnlyList<StatisticEntry> Entries {
            get {
                if (_resolved == null || _resolvedEpoch != s_epoch) {
                    _resolved = Resolve().Items;
                    _resolvedEpoch = s_epoch;
                }
                return _resolved;
            }
        }

        public void Add(StatisticEntry entry) {
            _entries.Add(entry);
            Invalidate();
        }

        /// <summary>Removes one of the set's own entries (an override goes back to the parent's). Returns true if it was there.</summary>
        public bool Remove(StatisticEntry entry) {
            var removed = _entries.Remove(entry);
            if (removed) Invalidate();
            return removed;
        }

        public void SetParent(StatisticSetDefinition parent) {
            _parent = parent;
            Invalidate();
        }

        /// <summary>Drops the cached result. Call after changing the set by any route other than the methods above.</summary>
        public void Invalidate() {
            _resolved = null;
            s_epoch++;
        }

        private LayerResolution<StatisticEntry> Resolve() {
            return LayerResolver.Resolve(
                this,
                set => set._parent,
                set => set._entries,
                null,
                entry => entry.Definition);
        }

        public void Validate(List<ValidationIssue> issues) {
            var seen = new HashSet<StatisticDefinition>();
            for (var i = 0; i < _entries.Count; i++) {
                var definition = _entries[i] != null ? _entries[i].Definition : null;
                if (definition == null) {
                    issues.Add(ValidationIssue.Error("Entry " + (i + 1) + " of the set '" + name + "' has no statistic.", this));
                } else if (!seen.Add(definition)) {
                    issues.Add(ValidationIssue.Warning("The set '" + name + "' lists '" + definition.name + "' twice. Only the first is used.", this));
                }
            }

            var overrideProblems = new List<string>();
            foreach (var entry in _entries) {
                if (entry != null) entry.FindOverrideProblems(overrideProblems);
            }
            foreach (var message in overrideProblems) issues.Add(ValidationIssue.Warning("In the set '" + name + "': " + message, this));

            foreach (var problem in Resolve().Problems) {
                switch (problem.Kind) {
                    case LayerProblemKind.Cycle:
                        issues.Add(ValidationIssue.Error("The parents of the set '" + name + "' form a cycle. The chain is cut where it repeats.", this));
                        break;
                    case LayerProblemKind.TooDeep:
                        issues.Add(ValidationIssue.Error("The set '" + name + "' has more than " + LayerResolver.MaxParents + " parents. Only the nearest " + LayerResolver.MaxParents + " apply.", this));
                        break;
                }
            }
        }

#if UNITY_EDITOR
        protected override void OnValidate() {
            base.OnValidate();
            Invalidate();
        }
#endif
    }
}
