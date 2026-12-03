using BBUnity.Identity;
namespace BBUnity.Diagnostics {
    /// <summary>One log line as it is handed to the sinks.</summary>
    public readonly struct LogEntry {

        public LogEntry(double time, LogChannel channel, LogLevel level, string message, UniqueId context) {
            Time = time;
            Channel = channel;
            Level = level;
            Message = message;
            Context = context;
        }

        /// <summary>Seconds since logging started.</summary>
        public double Time { get; }

        public LogChannel Channel { get; }

        public LogLevel Level { get; }

        public string Message { get; }

        /// <summary>The entity or object the line is about, or the default (invalid) id when there is none.</summary>
        public UniqueId Context { get; }
    }
}
