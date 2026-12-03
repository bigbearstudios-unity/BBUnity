using System.Collections.Generic;
using System.Text;
using BBUnity.Composition;
using BBUnity.Entities.Building;
using BBUnity.Statistics;

namespace BBUnity.Editor.Statistics {

    /// <summary>One statistic an entity ends up with, and where it came from.</summary>
    public sealed class EntityStatisticRow {

        public StatisticDefinition Statistic;
        /// <summary>"Resource" or "Value".</summary>
        public string Kind;
        /// <summary>The numbers that apply: "0 to 120" for a resource, "base 12" for a value, from the entry or else the definition.</summary>
        public string Numbers;
        /// <summary>The set that lists this statistic (the entity's own set or one of its parents), or null.</summary>
        public StatisticSetDefinition Origin;
        /// <summary>The behavior items the entry replaces for this entity, as short descriptions ("Statistic Threshold 'Flinched'").</summary>
        public List<string> ReplacedItems = new List<string>();
        /// <summary>Problems with the entry's replacements (an item the statistic no longer has).</summary>
        public List<string> Problems = new List<string>();
    }

    /// <summary>
    /// What an entity definition ends up with, for the inspector: each statistic its set resolves to, the numbers, the set each came
    /// from and the items it replaces. Plain logic so it can be tested; it answers "is my Brute set up right?" without running the game.
    /// </summary>
    public static class EntityStatisticsView {

        public static List<EntityStatisticRow> Build(EntityDefinition entity) {
            var rows = new List<EntityStatisticRow>();
            if (entity == null || entity.StatisticSet == null) return rows;

            foreach (var entry in entity.CollectStatistics()) {
                if (entry == null || entry.Definition == null) continue;
                var row = new EntityStatisticRow {
                    Statistic = entry.Definition,
                    Kind = entry.Definition is ResourceStatisticDefinition ? "Resource" : "Value",
                    Numbers = Numbers(entry),
                    Origin = StatisticSetLayers.OriginOf(entity.StatisticSet, entry.Definition)
                };
                foreach (var replacement in entry.ItemOverrides) {
                    if (replacement != null) row.ReplacedItems.Add(Describe(replacement));
                }
                entry.FindOverrideProblems(row.Problems);
                rows.Add(row);
            }
            return rows;
        }

        /// <summary>The numbers of an entry as text: its own override where it has one, else the definition's.</summary>
        public static string Numbers(StatisticEntry entry) {
            var resource = entry.Definition as ResourceStatisticDefinition;
            if (resource != null) {
                var minimum = entry.OverridesRange ? entry.Minimum : resource.Minimum;
                var maximum = entry.OverridesRange ? entry.Maximum : resource.BaseMaximum;
                return minimum + " to " + maximum;
            }
            var text = new StringBuilder("base ");
            text.Append(entry.OverridesBase ? entry.BaseValue : entry.Definition.BaseValue);
            if (entry.OverridesRange) text.Append(", range ").Append(entry.Minimum).Append(" to ").Append(entry.Maximum);
            return text.ToString();
        }

        /// <summary>A short description of a replaced item: its kind, and a threshold's name.</summary>
        public static string Describe(LayerItem item) {
            var threshold = item as StatisticThreshold;
            var label = TypeDropdown.BuildLabel(item.GetType());
            return threshold != null && threshold.Name.Length > 0 ? label + " '" + threshold.Name + "'" : label;
        }
    }
}
