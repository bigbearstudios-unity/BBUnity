using System.Collections.Generic;
using BBUnity.Entities.Building;
using BBUnity.Statistics;

namespace BBUnity.Editor.Statistics {

    /// <summary>
    /// Where a statistic or a set is used, for the statistics browser: the sets that list a statistic, and the entities whose resolved set
    /// has it. Plain logic over the lists it is given, so it can be tested without the asset database.
    /// </summary>
    public static class StatisticUsage {

        /// <summary>The sets that list the statistic in their own entries (a child that only inherits it is not listed).</summary>
        public static List<StatisticSetDefinition> SetsListing(StatisticDefinition statistic, IEnumerable<StatisticSetDefinition> sets) {
            var found = new List<StatisticSetDefinition>();
            if (statistic == null) return found;
            foreach (var set in sets) {
                if (set == null) continue;
                foreach (var entry in set.OwnEntries) {
                    if (entry != null && entry.Definition == statistic) { found.Add(set); break; }
                }
            }
            return found;
        }

        /// <summary>The entities whose statistic set resolves to include the statistic (through the set's parents too).</summary>
        public static List<EntityDefinition> EntitiesWith(StatisticDefinition statistic, IEnumerable<EntityDefinition> entities) {
            var found = new List<EntityDefinition>();
            if (statistic == null) return found;
            foreach (var entity in entities) {
                if (entity == null || entity.StatisticSet == null) continue;
                foreach (var entry in entity.CollectStatistics()) {
                    if (entry != null && entry.Definition == statistic) { found.Add(entity); break; }
                }
            }
            return found;
        }

        /// <summary>The entities that use the set directly or through a child of it.</summary>
        public static List<EntityDefinition> EntitiesUsing(StatisticSetDefinition set, IEnumerable<EntityDefinition> entities) {
            var found = new List<EntityDefinition>();
            if (set == null) return found;
            foreach (var entity in entities) {
                if (entity == null) continue;
                var visited = new HashSet<StatisticSetDefinition>();
                for (var layer = entity.StatisticSet; layer != null && visited.Add(layer); layer = layer.Parent) {
                    if (layer == set) { found.Add(entity); break; }
                }
            }
            return found;
        }
    }
}
