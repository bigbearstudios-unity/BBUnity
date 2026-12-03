using BBUnity.Identity;

namespace BBUnity.Diagnostics.Console {

    /// <summary>Where a console entry came from.</summary>
    public enum ConsoleSource {
        /// <summary>Logged through <see cref="BBLog"/>, so it has a real channel and level.</summary>
        BBLog,
        /// <summary>A plain Unity log (<c>Debug.Log</c>, a package, an engine error); its channel is <see cref="ConsoleEntry.UnityChannel"/>.</summary>
        Unity,
        /// <summary>An error or warning from the C# compiler, taken from the editor's compilation events (Unity does not log these); its channel is <see cref="ConsoleEntry.CompilerChannel"/>.</summary>
        Compiler,
    }

    /// <summary>
    /// One line held by the <see cref="ConsoleBuffer"/>: a log entry with the channel and level split out, and the stack
    /// trace Unity reported for it. It is the unit the console window filters, the ignore rules match and the
    /// formatters write.
    /// </summary>
    public sealed class ConsoleEntry {

        /// <summary>The channel given to entries that did not come through <see cref="BBLog"/>.</summary>
        public const string UnityChannel = "Unity";

        /// <summary>The channel given to compiler errors and warnings.</summary>
        public const string CompilerChannel = "Compiler";

        public ConsoleEntry(long id, double time, string channel, LogLevel level, string message, string stackTrace, ConsoleSource source, bool isException, UniqueId context) {
            Id = id;
            Time = time;
            Channel = channel ?? string.Empty;
            Level = level;
            Message = message ?? string.Empty;
            StackTrace = stackTrace ?? string.Empty;
            Source = source;
            IsException = isException;
            Context = context;
        }

        /// <summary>Grows by one for every entry the buffer takes, so it also gives the order.</summary>
        public long Id { get; }

        /// <summary>Seconds since logging started.</summary>
        public double Time { get; }

        public string Channel { get; }

        public LogLevel Level { get; }

        public string Message { get; }

        /// <summary>Unity's stack trace for the line; empty when Unity gave none (or has not yet, for a <see cref="BBLog"/> line).</summary>
        public string StackTrace { get; internal set; }

        public ConsoleSource Source { get; }

        /// <summary>True when Unity reported an exception.</summary>
        public bool IsException { get; }

        public UniqueId Context { get; }

        /// <summary>True for warnings, errors and fatal entries.</summary>
        public bool IsFailure => Level >= LogLevel.Warning && Level != LogLevel.None;
    }
}
