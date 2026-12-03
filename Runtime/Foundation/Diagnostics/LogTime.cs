using System.Diagnostics;

namespace BBUnity.Diagnostics {
    /// <summary>Seconds since the first log call. Unity's own clocks are main thread only, and logging is not.</summary>
    internal static class LogTime {

        private static readonly Stopwatch Watch = Stopwatch.StartNew();

        public static double Now => Watch.Elapsed.TotalSeconds;
    }
}
