using System;
using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Statistics;
using UnityEditor;

namespace BBUnity.Editor.Statistics {

    /// <summary>How a statistic of a set relates to the set's parent, as the inspector shows it.</summary>
    public enum StatisticSetState {
        /// <summary>The set's own entry; the parent does not list the statistic.</summary>
        Own,
        /// <summary>Comes from the parent unchanged.</summary>
        Inherited,
        /// <summary>The parent's entry is replaced by one of the set's own.</summary>
        Overridden
    }

    /// <summary>One line of the set layer view. <see cref="Origin"/> is the set that supplies the entry shown.</summary>
    public sealed class StatisticSetRow {

        public readonly StatisticSetState State;
        public readonly StatisticDefinition Statistic;
        public readonly StatisticEntry Inherited;
        public readonly StatisticEntry Own;
        public readonly StatisticSetDefinition Origin;

        public StatisticSetRow(StatisticSetState state, StatisticDefinition statistic, StatisticEntry inherited, StatisticEntry own, StatisticSetDefinition origin) {
            State = state;
            Statistic = statistic;
            Inherited = inherited;
            Own = own;
            Origin = origin;
        }

        /// <summary>The entry whose numbers the row shows: the replacement when overridden, else whichever there is.</summary>
        public StatisticEntry Shown => Own ?? Inherited;
    }

    /// <summary>
    /// What the inspector of a statistic set with a parent shows and does, as plain logic so it can be tested: the rows (each
    /// statistic as own, inherited or overridden, with the set it comes from) and the two actions on them. A set only adds and replaces,
    /// so there is no removal.
    /// </summary>
    public static class StatisticSetLayers {

        public static List<StatisticSetRow> Build(StatisticSetDefinition set) {
            var rows = new List<StatisticSetRow>();
            if (set == null) return rows;

            var ownByStatistic = new Dictionary<StatisticDefinition, StatisticEntry>();
            foreach (var own in set.OwnEntries) {
                if (own != null && own.Definition != null && !ownByStatistic.ContainsKey(own.Definition)) ownByStatistic.Add(own.Definition, own);
            }

            var handled = new HashSet<StatisticDefinition>();
            var parent = set.Parent;
            if (parent != null && parent != set) {
                foreach (var inherited in parent.Entries) {
                    var statistic = inherited.Definition;
                    if (statistic == null) continue;
                    StatisticEntry own;
                    if (ownByStatistic.TryGetValue(statistic, out own)) {
                        handled.Add(statistic);
                        rows.Add(new StatisticSetRow(StatisticSetState.Overridden, statistic, inherited, own, set));
                    } else {
                        rows.Add(new StatisticSetRow(StatisticSetState.Inherited, statistic, inherited, null, OriginOf(parent, statistic)));
                    }
                }
            }

            foreach (var pair in ownByStatistic) {
                if (!handled.Contains(pair.Key)) rows.Add(new StatisticSetRow(StatisticSetState.Own, pair.Key, null, pair.Value, set));
            }
            return rows;
        }

        /// <summary>The first set, from <paramref name="set"/> up its parents, that lists the statistic itself, or null. Bounded, so a parent cycle cannot hang.</summary>
        public static StatisticSetDefinition OriginOf(StatisticSetDefinition set, StatisticDefinition statistic) {
            var visited = new HashSet<StatisticSetDefinition>();
            for (var layer = set; layer != null && visited.Add(layer) && visited.Count <= LayerResolver.MaxParents + 1; layer = layer.Parent) {
                foreach (var entry in layer.OwnEntries) {
                    if (entry != null && entry.Definition == statistic) return layer;
                }
            }
            return null;
        }

        /// <summary>Copies the parent's entry into the set as its own, so it can be edited. The parent is untouched.</summary>
        public static StatisticEntry Override(StatisticSetDefinition set, StatisticEntry inherited) {
            if (set == null) throw new ArgumentNullException(nameof(set));
            if (inherited == null) throw new ArgumentNullException(nameof(inherited));
            var copy = inherited.Clone();
            Undo.RecordObject(set, "Override statistic");
            set.Add(copy);
            EditorUtility.SetDirty(set);
            return copy;
        }

        /// <summary>Drops the set's own entry, so the parent's applies again.</summary>
        public static void RevertToParent(StatisticSetDefinition set, StatisticEntry own) {
            if (set == null) throw new ArgumentNullException(nameof(set));
            Undo.RecordObject(set, "Revert statistic to parent");
            set.Remove(own);
            EditorUtility.SetDirty(set);
        }
    }
}
