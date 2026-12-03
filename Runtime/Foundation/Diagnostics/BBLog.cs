using System;
using BBUnity.Identity;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Diagnostics {
    /// <summary>
    /// The logging facade. It is an instance, not a static class (it is reached as <c>Game.Diagnostics.Log</c> once the
    /// game facade exists). Entries go to its sinks when their level passes the channel's level, or the minimum level
    /// for channels with no setting. A call below the active level allocates nothing: use the format overloads
    /// (<c>Info(channel, "Hit {0}", target)</c>) rather than building the string yourself, and check
    /// <see cref="IsEnabled"/> before work that is expensive to prepare.
    /// </summary>
    public sealed class BBLog {

        private readonly object _gate = new object();
        private ILogSink[] _sinks = new ILogSink[0];
        private Dictionary<string, LogLevel> _channelLevels = new Dictionary<string, LogLevel>(StringComparer.OrdinalIgnoreCase);

        public BBLog(LogLevel minimumLevel = LogLevel.Info) {
            MinimumLevel = minimumLevel;
        }

        /// <summary>The level for channels with no setting of their own.</summary>
        public LogLevel MinimumLevel { get; set; }

        /// <summary>Gives one channel its own minimum level, such as Trace for AI while debugging it.</summary>
        public void SetChannelLevel(LogChannel channel, LogLevel level) {
            lock (_gate) {
                var copy = new Dictionary<string, LogLevel>(_channelLevels, StringComparer.OrdinalIgnoreCase);
                copy[channel.Name] = level;
                _channelLevels = copy;
            }
        }

        /// <summary>Returns the channel to the minimum level.</summary>
        public void ClearChannelLevel(LogChannel channel) {
            lock (_gate) {
                var copy = new Dictionary<string, LogLevel>(_channelLevels, StringComparer.OrdinalIgnoreCase);
                copy.Remove(channel.Name);
                _channelLevels = copy;
            }
        }

        public LogLevel LevelFor(LogChannel channel) {
            LogLevel level;
            return channel.Name != null && _channelLevels.TryGetValue(channel.Name, out level) ? level : MinimumLevel;
        }

        public bool IsEnabled(LogChannel channel, LogLevel level) {
            return level != LogLevel.None && level >= LevelFor(channel);
        }

        public void AddSink(ILogSink sink) {
            if (sink == null) throw new ArgumentNullException(nameof(sink));
            lock (_gate) {
                var copy = new ILogSink[_sinks.Length + 1];
                Array.Copy(_sinks, copy, _sinks.Length);
                copy[_sinks.Length] = sink;
                _sinks = copy;
            }
        }

        public void RemoveSink(ILogSink sink) {
            lock (_gate) {
                var list = new List<ILogSink>(_sinks);
                if (list.Remove(sink)) _sinks = list.ToArray();
            }
        }

        public void Log(LogChannel channel, LogLevel level, string message, UniqueId context = default) {
            if (!IsEnabled(channel, level)) return;
            var entry = new LogEntry(LogTime.Now, channel, level, message, context);
            var sinks = _sinks;
            for (var i = 0; i < sinks.Length; i++) {
                try {
                    sinks[i].Write(entry);
                } catch (Exception e) {
                    // A broken sink must not stop the others or the caller, and cannot log through itself.
                    FailureHook.Exception(e);
                }
            }
        }

        public void Log<T>(LogChannel channel, LogLevel level, string format, T arg) {
            if (IsEnabled(channel, level)) Log(channel, level, string.Format(format, arg));
        }

        public void Log<T1, T2>(LogChannel channel, LogLevel level, string format, T1 arg1, T2 arg2) {
            if (IsEnabled(channel, level)) Log(channel, level, string.Format(format, arg1, arg2));
        }

        public void Log<T1, T2, T3>(LogChannel channel, LogLevel level, string format, T1 arg1, T2 arg2, T3 arg3) {
            if (IsEnabled(channel, level)) Log(channel, level, string.Format(format, arg1, arg2, arg3));
        }

        public void Trace(LogChannel channel, string message) { Log(channel, LogLevel.Trace, message); }
        public void Info(LogChannel channel, string message) { Log(channel, LogLevel.Info, message); }
        public void Warning(LogChannel channel, string message) { Log(channel, LogLevel.Warning, message); }
        public void Error(LogChannel channel, string message) { Log(channel, LogLevel.Error, message); }
        public void Fatal(LogChannel channel, string message) { Log(channel, LogLevel.Fatal, message); }

        public void Trace<T>(LogChannel channel, string format, T arg) { Log(channel, LogLevel.Trace, format, arg); }
        public void Info<T>(LogChannel channel, string format, T arg) { Log(channel, LogLevel.Info, format, arg); }
        public void Warning<T>(LogChannel channel, string format, T arg) { Log(channel, LogLevel.Warning, format, arg); }
        public void Error<T>(LogChannel channel, string format, T arg) { Log(channel, LogLevel.Error, format, arg); }
        public void Fatal<T>(LogChannel channel, string format, T arg) { Log(channel, LogLevel.Fatal, format, arg); }

        public void Trace<T1, T2>(LogChannel channel, string format, T1 a, T2 b) { Log(channel, LogLevel.Trace, format, a, b); }
        public void Info<T1, T2>(LogChannel channel, string format, T1 a, T2 b) { Log(channel, LogLevel.Info, format, a, b); }
        public void Warning<T1, T2>(LogChannel channel, string format, T1 a, T2 b) { Log(channel, LogLevel.Warning, format, a, b); }
        public void Error<T1, T2>(LogChannel channel, string format, T1 a, T2 b) { Log(channel, LogLevel.Error, format, a, b); }
        public void Fatal<T1, T2>(LogChannel channel, string format, T1 a, T2 b) { Log(channel, LogLevel.Fatal, format, a, b); }

        public void Warning<T1, T2, T3>(LogChannel channel, string format, T1 a, T2 b, T3 c) { Log(channel, LogLevel.Warning, format, a, b, c); }
        public void Error<T1, T2, T3>(LogChannel channel, string format, T1 a, T2 b, T3 c) { Log(channel, LogLevel.Error, format, a, b, c); }
    }
}
