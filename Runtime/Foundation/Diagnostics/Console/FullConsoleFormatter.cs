using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BBUnity.Diagnostics.Console {

    /// <summary>Every line with its time, level, channel, message and full stack trace; nothing is dropped.</summary>
    public sealed class FullConsoleFormatter : IConsoleFormatter {

        public string Name => "Full";

        public string Description => "Everything: time, level, channel, message and the whole stack trace.";

        public string Format(IReadOnlyList<ConsoleEntry> entries) {
            var text = new StringBuilder();
            for (var i = 0; i < entries.Count; i++) {
                var entry = entries[i];
                text.Append('[').Append(entry.Time.ToString("0.000", CultureInfo.InvariantCulture)).Append("s] ");
                text.Append(entry.Level).Append(" [").Append(entry.Channel).Append("] ").AppendLine(entry.Message);
                if (entry.StackTrace.Length > 0) text.AppendLine(entry.StackTrace.TrimEnd());
            }
            return text.ToString();
        }
    }
}
