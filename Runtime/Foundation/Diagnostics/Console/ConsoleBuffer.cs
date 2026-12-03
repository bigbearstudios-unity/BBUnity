using System;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Diagnostics.Console {

    /// <summary>
    /// Everything that was logged, in order: the lines sent through <see cref="BBLog"/> (through a
    /// <see cref="ConsoleBufferSink"/>) and every plain Unity log (through Unity's log callback, any thread). It keeps
    /// the last <see cref="Capacity"/> lines and lets the console window, the copy formatters and a later in-game
    /// console read them. Nothing here writes to the Unity console and nothing is ever hidden: ignoring a line is the
    /// reader's choice (<see cref="ConsoleView"/>).
    /// </summary>
    /// <remarks>
    /// A <see cref="BBLog"/> line normally reaches Unity's console too, and so comes back through the Unity callback.
    /// The sink notes that it expects the echo, and the buffer then gives the stack trace to the line it already holds
    /// instead of adding a second one. For that the buffer sink must be added to the log <b>before</b> the console sink.
    /// </remarks>
    public sealed class ConsoleBuffer : IDisposable {

        private const int MaximumPendingEchoes = 512;

        private static ConsoleBuffer _shared;

        private readonly object _gate = new object();
        private readonly ConsoleEntry[] _entries;
        private readonly Action<Application.LogCallback> _subscribe;
        private readonly Action<Application.LogCallback> _unsubscribe;
        private readonly Dictionary<string, Queue<ConsoleEntry>> _pendingEchoes = new Dictionary<string, Queue<ConsoleEntry>>();
        private readonly HashSet<string> _compilerTexts = new HashSet<string>();
        private int _pendingCount;
        private int _next;
        private int _count;
        private long _nextId = 1;
        private int _version;
        private bool _installed;

        /// <summary>A buffer that listens to Unity's own log callback once <see cref="Install"/> is called.</summary>
        public ConsoleBuffer(int capacity = 5000) : this(capacity, callback => Application.logMessageReceivedThreaded += callback, callback => Application.logMessageReceivedThreaded -= callback) { }

        /// <summary>A buffer that listens through the given subscription instead of Unity's, so a test can feed it without logging to the console.</summary>
        public ConsoleBuffer(int capacity, Action<Application.LogCallback> subscribe, Action<Application.LogCallback> unsubscribe) {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _entries = new ConsoleEntry[capacity];
            _subscribe = subscribe ?? throw new ArgumentNullException(nameof(subscribe));
            _unsubscribe = unsubscribe ?? throw new ArgumentNullException(nameof(unsubscribe));
        }

        /// <summary>The buffer the editor window and the default game log share.</summary>
        public static ConsoleBuffer Shared {
            get { return _shared ?? (_shared = new ConsoleBuffer()); }
        }

        public int Capacity => _entries.Length;

        public int Count {
            get { lock (_gate) return _count; }
        }

        /// <summary>Changes on every add, clear and restore; a reader that polls compares it with the last value it saw.</summary>
        public int Version {
            get { lock (_gate) return _version; }
        }

        public bool IsInstalled => _installed;

        /// <summary>Starts listening to Unity's log callback. Safe to call more than once.</summary>
        public void Install() {
            if (_installed) return;
            _installed = true;
            _subscribe(OnUnityLog);
        }

        public void Dispose() {
            if (!_installed) return;
            _installed = false;
            _unsubscribe(OnUnityLog);
        }

        /// <summary>Adds a line that came through <see cref="BBLog"/>.</summary>
        /// <param name="expectEcho">True when the log also writes this line to Unity's console, so the callback will report it again.</param>
        public ConsoleEntry Add(in LogEntry entry, bool expectEcho) {
            lock (_gate) {
                var created = new ConsoleEntry(_nextId++, entry.Time, entry.Channel.Name, entry.Level, entry.Message, null, ConsoleSource.BBLog, false, entry.Context);
                Store(created);
                if (expectEcho) {
                    if (_pendingCount >= MaximumPendingEchoes) {
                        _pendingEchoes.Clear();
                        _pendingCount = 0;
                    }
                    var key = "[" + created.Channel + "] " + created.Message;
                    Queue<ConsoleEntry> queue;
                    if (!_pendingEchoes.TryGetValue(key, out queue)) {
                        queue = new Queue<ConsoleEntry>();
                        _pendingEchoes[key] = queue;
                    }
                    queue.Enqueue(created);
                    _pendingCount++;
                }
                return created;
            }
        }

        /// <summary>
        /// Adds a compiler error or warning. The editor tells the console about these (Unity does not log them), so the buffer
        /// holds them beside everything else. The file and line go into a stack-trace line, so the console can open the source.
        /// </summary>
        public ConsoleEntry AddCompilerMessage(LogLevel level, string message, string file, int line) {
            lock (_gate) {
                var stack = string.IsNullOrEmpty(file) || line <= 0 ? string.Empty : "Compiler:Message () (at " + file + ":" + line + ")";
                var created = new ConsoleEntry(_nextId++, LogTime.Now, ConsoleEntry.CompilerChannel, level, message, stack, ConsoleSource.Compiler, false, default);
                _compilerTexts.Add(message ?? string.Empty);
                Store(created);
                return created;
            }
        }

        /// <summary>
        /// Takes out the compiler lines, because a new compilation is starting and reports everything that is still wrong. Without
        /// this a fixed error would stay in the console until it was cleared.
        /// </summary>
        public void RemoveCompilerMessages() {
            lock (_gate) {
                _compilerTexts.Clear();
                var kept = new List<ConsoleEntry>(_count);
                foreach (var entry in Snapshot()) {
                    if (entry.Source != ConsoleSource.Compiler) kept.Add(entry);
                }
                if (kept.Count == _count) return;
                Array.Clear(_entries, 0, _entries.Length);
                _next = 0;
                _count = 0;
                foreach (var entry in kept) Store(entry);
            }
        }

        /// <summary>The lines held, oldest first.</summary>
        public List<ConsoleEntry> Snapshot() {
            lock (_gate) {
                var result = new List<ConsoleEntry>(_count);
                var start = (_next - _count + _entries.Length) % _entries.Length;
                for (var i = 0; i < _count; i++) result.Add(_entries[(start + i) % _entries.Length]);
                return result;
            }
        }

        public void Clear() {
            lock (_gate) {
                Array.Clear(_entries, 0, _entries.Length);
                _pendingEchoes.Clear();
                _compilerTexts.Clear();
                _pendingCount = 0;
                _next = 0;
                _count = 0;
                _version++;
            }
        }

        /// <summary>Puts back lines saved before a domain reload, ahead of anything logged since. They get new ids.</summary>
        public void Restore(IReadOnlyList<ConsoleEntry> saved) {
            if (saved == null || saved.Count == 0) return;
            lock (_gate) {
                var current = Snapshot();
                Array.Clear(_entries, 0, _entries.Length);
                _next = 0;
                _count = 0;
                _pendingEchoes.Clear();
                _pendingCount = 0;
                foreach (var entry in saved) Store(Renumber(entry));
                foreach (var entry in current) Store(Renumber(entry));
            }
        }

        private ConsoleEntry Renumber(ConsoleEntry entry) {
            return new ConsoleEntry(_nextId++, entry.Time, entry.Channel, entry.Level, entry.Message, entry.StackTrace, entry.Source, entry.IsException, entry.Context);
        }

        private void OnUnityLog(string condition, string stackTrace, LogType type) {
            Handle(condition, stackTrace, type);
        }

        /// <summary>The Unity callback's work, separate from the callback so tests can drive it.</summary>
        internal void Handle(string condition, string stackTrace, LogType type) {
            lock (_gate) {
                // If Unity does log a compiler message, the line is already held from the compilation event.
                if (condition != null && _compilerTexts.Contains(condition)) return;

                Queue<ConsoleEntry> queue;
                if (_pendingCount > 0 && condition != null && _pendingEchoes.TryGetValue(condition, out queue)) {
                    var held = queue.Dequeue();
                    _pendingCount--;
                    if (queue.Count == 0) _pendingEchoes.Remove(condition);
                    if (string.IsNullOrEmpty(held.StackTrace)) held.StackTrace = stackTrace ?? string.Empty;
                    _version++;
                    return;
                }

                Store(new ConsoleEntry(_nextId++, LogTime.Now, ConsoleEntry.UnityChannel, LevelOf(type), condition, stackTrace, ConsoleSource.Unity, type == LogType.Exception, default));
            }
        }

        private static LogLevel LevelOf(LogType type) {
            switch (type) {
                case LogType.Warning: return LogLevel.Warning;
                case LogType.Error:
                case LogType.Assert:
                case LogType.Exception: return LogLevel.Error;
                default: return LogLevel.Info;
            }
        }

        private void Store(ConsoleEntry entry) {
            _entries[_next] = entry;
            _next = (_next + 1) % _entries.Length;
            if (_count < _entries.Length) _count++;
            _version++;
        }
    }

    /// <summary>Feeds the lines of a <see cref="BBLog"/> into a <see cref="ConsoleBuffer"/>.</summary>
    public sealed class ConsoleBufferSink : ILogSink {

        private readonly ConsoleBuffer _buffer;
        private readonly bool _expectEcho;

        /// <param name="expectEcho">True when the same log has a <see cref="UnityConsoleSink"/> (which must be added after this sink).</param>
        public ConsoleBufferSink(ConsoleBuffer buffer, bool expectEcho) {
            _buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
            _expectEcho = expectEcho;
        }

        public void Write(in LogEntry entry) {
            _buffer.Add(entry, _expectEcho);
        }
    }
}
