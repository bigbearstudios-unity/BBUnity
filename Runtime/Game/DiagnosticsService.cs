using BBUnity.Diagnostics;
using BBUnity.Diagnostics.Console;

namespace BBUnity {

    /// <summary>
    /// What diagnostics the game has, reached as <c>Game.Diagnostics</c>. For now it holds the log and the history of
    /// everything logged: the in-game console, telemetry, reports and overlays arrive in their own phases
    /// (Diagnostics.md). The log writes to the Unity console unless the host or a test hands in another one.
    /// </summary>
    public sealed class DiagnosticsService {

        public DiagnosticsService(BBLog log = null) {
            if (log == null) {
                History = ConsoleBuffer.Shared;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                History.Install();
#endif
                log = new BBLog();
                // The buffer goes first: the Unity console echoes each line back, and the buffer must already hold it.
                log.AddSink(new ConsoleBufferSink(History, true));
                Console = new UnityConsoleSink();
                log.AddSink(Console);
            }
            Log = log;
        }

        public BBLog Log { get; }

        /// <summary>The console sink of the default log, so a test can take it off and capture instead; null when a log was handed in.</summary>
        public UnityConsoleSink Console { get; }

        /// <summary>Everything logged, through the log and through plain Unity logs; the BBUnity Console window and the copy formatters read it. Null when a log was handed in.</summary>
        public ConsoleBuffer History { get; }
    }
}
