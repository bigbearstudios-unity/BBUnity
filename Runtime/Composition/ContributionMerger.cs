using System;
using System.Collections.Generic;
using BBUnity.Identity;
using BBUnity.Support.Validation;

namespace BBUnity.Composition {

    /// <summary>One entry of a merged table and where it came from.</summary>
    public readonly struct MergedEntry<TEntry> {

        public MergedEntry(TEntry entry, string source, UniqueId contributionId) {
            Entry = entry;
            Source = source;
            ContributionId = contributionId;
        }

        public TEntry Entry { get; }

        /// <summary>The base game or the pack that added it.</summary>
        public string Source { get; }

        /// <summary>The contribution that added it, or the default id for an entry of the base table.</summary>
        public UniqueId ContributionId { get; }
    }

    /// <summary>The outcome of a merge.</summary>
    public sealed class MergeResult<TEntry> {

        public List<MergedEntry<TEntry>> Items { get; } = new List<MergedEntry<TEntry>>();

        /// <summary>One error for each conflict a contribution with the <see cref="ConflictPolicy.Error"/> policy ran into.</summary>
        public List<ValidationIssue> Issues { get; } = new List<ValidationIssue>();

        public List<TEntry> Entries {
            get {
                var entries = new List<TEntry>(Items.Count);
                foreach (var item in Items) entries.Add(item.Entry);
                return entries;
            }
        }
    }

    /// <summary>
    /// The one merge every system uses for tables and lists that packs can add to (weighted tables, menus, settings,
    /// credits, relation matrices), so none writes its own. The order is fixed: the base entries first, then
    /// contributions by order, then by source, then by id. An entry with the same key as an earlier one follows the
    /// contribution's conflict policy; an entry with no key never conflicts. A merge is a pure function of its inputs, so
    /// running it again after a source is removed gives the table as if that source had never been there.
    /// </summary>
    public static class ContributionMerger {

        /// <param name="baseEntries">The target's own entries, in order.</param>
        /// <param name="contributions">The contributions to apply, in any order.</param>
        /// <param name="keyOf">The key that makes two entries the same thing (an item id, a menu entry id), or null for an entry that never conflicts.</param>
        public static MergeResult<TEntry> Merge<TEntry>(IEnumerable<TEntry> baseEntries, IEnumerable<IContribution<TEntry>> contributions, Func<TEntry, string> keyOf) {
            if (keyOf == null) throw new ArgumentNullException(nameof(keyOf));
            var result = new MergeResult<TEntry>();
            var items = result.Items;

            if (baseEntries != null) {
                foreach (var entry in baseEntries) items.Add(new MergedEntry<TEntry>(entry, DefinitionRegistry.BaseSource, default));
            }
            if (contributions == null) return result;

            var ordered = new List<IContribution<TEntry>>(contributions);
            ordered.Sort(Compare);

            foreach (var contribution in ordered) {
                foreach (var entry in contribution.Entries) {
                    var key = keyOf(entry);
                    var merged = new MergedEntry<TEntry>(entry, contribution.Source, contribution.Id);
                    var first = key == null ? -1 : IndexOfKey(items, key, keyOf);
                    if (first < 0 || contribution.Policy == ConflictPolicy.Append) {
                        items.Add(merged);
                    } else if (contribution.Policy == ConflictPolicy.Replace) {
                        items[first] = merged;
                        for (var i = items.Count - 1; i > first; i--) {
                            if (keyOf(items[i].Entry) == key) items.RemoveAt(i);
                        }
                    } else {
                        result.Issues.Add(ValidationIssue.Error("'" + contribution.Id + "' from '" + contribution.Source + "' adds '" + key + "', which '" + items[first].Source + "' already has.", null));
                    }
                }
            }
            return result;
        }

        private static int IndexOfKey<TEntry>(List<MergedEntry<TEntry>> items, string key, Func<TEntry, string> keyOf) {
            for (var i = 0; i < items.Count; i++) {
                if (string.Equals(keyOf(items[i].Entry), key, StringComparison.Ordinal)) return i;
            }
            return -1;
        }

        private static int Compare<TEntry>(IContribution<TEntry> a, IContribution<TEntry> b) {
            var byOrder = a.Order.CompareTo(b.Order);
            if (byOrder != 0) return byOrder;
            var bySource = string.CompareOrdinal(a.Source, b.Source);
            if (bySource != 0) return bySource;
            return string.CompareOrdinal(a.Id.Text, b.Id.Text);
        }
    }

    /// <summary>
    /// A target's base entries plus the contributions that have been loaded for it. A pack adds its contributions when it
    /// loads and <see cref="RemoveSource"/> takes them away when it unloads; <see cref="Merge"/> then gives the current table.
    /// </summary>
    public sealed class ContributionSet<TEntry> {

        private readonly List<TEntry> _baseEntries;
        private readonly Func<TEntry, string> _keyOf;
        private readonly List<IContribution<TEntry>> _contributions = new List<IContribution<TEntry>>();

        public ContributionSet(IEnumerable<TEntry> baseEntries, Func<TEntry, string> keyOf) {
            _baseEntries = new List<TEntry>(baseEntries ?? new TEntry[0]);
            _keyOf = keyOf ?? throw new ArgumentNullException(nameof(keyOf));
        }

        public int ContributionCount => _contributions.Count;

        public void Add(IContribution<TEntry> contribution) {
            if (contribution == null) throw new ArgumentNullException(nameof(contribution));
            if (!_contributions.Contains(contribution)) _contributions.Add(contribution);
        }

        /// <summary>Removes every contribution from the source (a pack unloading). Returns how many went.</summary>
        public int RemoveSource(string source) {
            return _contributions.RemoveAll(c => string.Equals(c.Source, source, StringComparison.Ordinal));
        }

        public MergeResult<TEntry> Merge() {
            return ContributionMerger.Merge(_baseEntries, _contributions, _keyOf);
        }
    }
}
