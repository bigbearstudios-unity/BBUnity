using System;
using System.Collections.Generic;

namespace BBUnity.Diagnostics {
    /// <summary>Keeps the last <see cref="Capacity"/> entries in memory, for the console window and error reports.</summary>
    public sealed class RingBufferSink : ILogSink {

        private readonly object _gate = new object();
        private readonly LogEntry[] _entries;
        private int _next;
        private int _count;

        public RingBufferSink(int capacity = 2000) {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _entries = new LogEntry[capacity];
        }

        public int Capacity => _entries.Length;

        public int Count {
            get { lock (_gate) return _count; }
        }

        public void Write(in LogEntry entry) {
            lock (_gate) {
                _entries[_next] = entry;
                _next = (_next + 1) % _entries.Length;
                if (_count < _entries.Length) _count++;
            }
        }

        /// <summary>The buffered entries, oldest first.</summary>
        public List<LogEntry> Snapshot() {
            lock (_gate) {
                var result = new List<LogEntry>(_count);
                var start = (_next - _count + _entries.Length) % _entries.Length;
                for (var i = 0; i < _count; i++) result.Add(_entries[(start + i) % _entries.Length]);
                return result;
            }
        }

        public void Clear() {
            lock (_gate) {
                Array.Clear(_entries, 0, _entries.Length);
                _next = 0;
                _count = 0;
            }
        }
    }
}
