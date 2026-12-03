using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BBUnity.Diagnostics.Console {

    /// <summary>What a <see cref="CompactConsoleFormatter"/> keeps. Every option can be changed; the defaults suit pasting into a chat.</summary>
    public sealed class CompactOptions {

        public string Name = "Compact";
        public string Description = "[Channel] message, with a level letter for problems, repeats counted and a few useful stack frames for errors.";

        /// <summary>Lines below this level are left out.</summary>
        public LogLevel MinimumLevel = LogLevel.Trace;

        /// <summary>Start each line with its time in seconds.</summary>
        public bool Timestamps;

        /// <summary>How many stack frames to keep under an error (and fatal) line.</summary>
        public int ErrorStackFrames = 3;

        /// <summary>How many stack frames to keep under a warning.</summary>
        public int WarningStackFrames;

        /// <summary>Write identical lines once, with <c>×N</c>.</summary>
        public bool CollapseDuplicates = true;

        /// <summary>Drop engine, framework and logging frames (UnityEngine, UnityEditor, System, BBUnity.Diagnostics).</summary>
        public bool SkipPlumbingFrames = true;

        /// <summary>Write a frame as <c>Class.Method (File.cs:12)</c> instead of Unity's long form.</summary>
        public bool ShortFrames = true;
    }

    /// <summary>
    /// The short form: <c>[Channel] message</c>, a leading <c>W</c> or <c>E</c> for problems, repeated lines written once with a
    /// count, and only the stack frames that matter. It exists to save tokens and reading time.
    /// </summary>
    public sealed class CompactConsoleFormatter : IConsoleFormatter {

        private readonly CompactOptions _options;

        public CompactConsoleFormatter() : this(new CompactOptions()) { }

        public CompactConsoleFormatter(CompactOptions options) {
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        public string Name => _options.Name;

        public string Description => _options.Description;

        public string Format(IReadOnlyList<ConsoleEntry> entries) {
            var kept = new List<ConsoleEntry>();
            var counts = new List<int>();
            var index = new Dictionary<string, int>();

            for (var i = 0; i < entries.Count; i++) {
                var entry = entries[i];
                if (entry.Level < _options.MinimumLevel) continue;

                if (_options.CollapseDuplicates) {
                    var key = entry.Channel + "\u0001" + (int)entry.Level + "\u0001" + entry.Message;
                    int found;
                    if (index.TryGetValue(key, out found)) {
                        counts[found]++;
                        continue;
                    }
                    index[key] = kept.Count;
                }
                kept.Add(entry);
                counts.Add(1);
            }

            var text = new StringBuilder();
            for (var i = 0; i < kept.Count; i++) {
                Append(text, kept[i], counts[i]);
            }
            return text.ToString();
        }

        private void Append(StringBuilder text, ConsoleEntry entry, int count) {
            if (_options.Timestamps) text.Append('[').Append(entry.Time.ToString("0.0", CultureInfo.InvariantCulture)).Append("s] ");
            var marker = MarkerFor(entry.Level);
            if (marker.Length > 0) text.Append(marker).Append(' ');
            text.Append('[').Append(entry.Channel).Append("] ").Append(entry.Message);
            if (count > 1) text.Append(" ×").Append(count);
            text.AppendLine();

            var frames = FramesFor(entry.Level);
            if (frames <= 0 || entry.StackTrace.Length == 0) return;

            var written = 0;
            foreach (var frame in StackTraceParser.Parse(entry.StackTrace)) {
                if (written >= frames) break;
                if (_options.SkipPlumbingFrames && frame.IsPlumbing) continue;
                text.Append("    at ").AppendLine(_options.ShortFrames ? frame.ToShortString() : frame.Raw);
                written++;
            }
        }

        private int FramesFor(LogLevel level) {
            if (level >= LogLevel.Error && level != LogLevel.None) return _options.ErrorStackFrames;
            if (level == LogLevel.Warning) return _options.WarningStackFrames;
            return 0;
        }

        private static string MarkerFor(LogLevel level) {
            switch (level) {
                case LogLevel.Warning: return "W";
                case LogLevel.Error: return "E";
                case LogLevel.Fatal: return "F";
                case LogLevel.Trace: return "T";
                default: return string.Empty;
            }
        }
    }
}
