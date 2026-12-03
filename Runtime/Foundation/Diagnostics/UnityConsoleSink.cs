using System;
using UnityEngine;

namespace BBUnity.Diagnostics {
    /// <summary>Writes entries to the Unity console as "[Channel] message".</summary>
    public sealed class UnityConsoleSink : ILogSink {

        private readonly Action<LogType, string> _write;

        public UnityConsoleSink() : this(null) { }

        /// <param name="write">Where the text goes, with the Unity log type it maps to; null for the Unity console. A test passes its own so nothing prints.</param>
        public UnityConsoleSink(Action<LogType, string> write) {
            _write = write ?? WriteToConsole;
        }

        public void Write(in LogEntry entry) {
            var text = "[" + entry.Channel + "] " + entry.Message;
            switch (entry.Level) {
                case LogLevel.Warning:
                    _write(LogType.Warning, text);
                    break;
                case LogLevel.Error:
                case LogLevel.Fatal:
                    _write(LogType.Error, text);
                    break;
                default:
                    _write(LogType.Log, text);
                    break;
            }
        }

        private static void WriteToConsole(LogType type, string text) {
            switch (type) {
                case LogType.Warning:
                    Debug.LogWarning(text);
                    break;
                case LogType.Error:
                    Debug.LogError(text);
                    break;
                default:
                    Debug.Log(text);
                    break;
            }
        }
    }
}
