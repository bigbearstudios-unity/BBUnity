using System;
using System.Collections.Generic;

namespace BBUnity.Diagnostics.Console {

    /// <summary>One row of the console: a line, how many identical lines it stands for, and whether a rule hides it.</summary>
    public readonly struct ConsoleRow {

        public ConsoleRow(ConsoleEntry entry, int count, bool ignored) {
            Entry = entry;
            Count = count;
            Ignored = ignored;
        }

        public ConsoleEntry Entry { get; }

        /// <summary>1 for a line on its own; more when identical lines were collapsed into this one.</summary>
        public int Count { get; }

        public bool Ignored { get; }
    }

    /// <summary>Turns the buffer into the rows the console shows: filter, ignore rules, then optional collapsing of identical lines.</summary>
    public static class ConsoleView {

        /// <param name="entries">The buffer's lines, oldest first.</param>
        /// <param name="filter">Levels, channels and search; null shows everything.</param>
        /// <param name="rules">The ignore rules, or null for none.</param>
        /// <param name="showIgnored">True to keep ignored lines in the result (flagged), false to leave them out.</param>
        /// <param name="collapse">True to merge identical lines (same channel, level and message) into the first one, with a count.</param>
        /// <param name="rows">Receives the rows; it is cleared first.</param>
        public static void Build(IReadOnlyList<ConsoleEntry> entries, ConsoleFilter filter, ConsoleIgnoreRules rules, bool showIgnored, bool collapse, List<ConsoleRow> rows) {
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            rows.Clear();

            Dictionary<string, int> firstRowOf = collapse ? new Dictionary<string, int>() : null;

            for (var i = 0; i < entries.Count; i++) {
                var entry = entries[i];
                if (filter != null && !filter.Passes(entry)) continue;

                var ignored = rules != null && rules.IsIgnored(entry);
                if (ignored && !showIgnored) continue;

                if (collapse) {
                    var key = entry.Channel + "\u0001" + (int)entry.Level + "\u0001" + entry.Message;
                    int index;
                    if (firstRowOf.TryGetValue(key, out index)) {
                        var existing = rows[index];
                        rows[index] = new ConsoleRow(existing.Entry, existing.Count + 1, existing.Ignored);
                        continue;
                    }
                    firstRowOf[key] = rows.Count;
                }
                rows.Add(new ConsoleRow(entry, 1, ignored));
            }
        }

        /// <summary>The distinct channels in the lines, sorted, for the channel filter menu.</summary>
        public static List<string> Channels(IReadOnlyList<ConsoleEntry> entries) {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<string>();
            for (var i = 0; i < entries.Count; i++) {
                if (seen.Add(entries[i].Channel)) result.Add(entries[i].Channel);
            }
            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }

        /// <summary>The lines the given rows stand for, with a collapsed row expanded to its count (at most <paramref name="perRowLimit"/> times), ready for a formatter.</summary>
        public static List<ConsoleEntry> Expand(IReadOnlyList<ConsoleRow> rows, int perRowLimit = 1000) {
            var result = new List<ConsoleEntry>();
            for (var i = 0; i < rows.Count; i++) {
                var times = Math.Min(Math.Max(1, rows[i].Count), perRowLimit);
                for (var n = 0; n < times; n++) result.Add(rows[i].Entry);
            }
            return result;
        }
    }
}
