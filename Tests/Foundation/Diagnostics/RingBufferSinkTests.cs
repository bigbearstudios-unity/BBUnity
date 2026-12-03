using System;
using NUnit.Framework;

namespace BBUnity.Diagnostics.Tests {
    public class RingBufferSinkTests {

        private static LogEntry Line(string message) {
            return new LogEntry(0, new LogChannel("T"), LogLevel.Info, message, default);
        }

        [Test]
        public void Keeps_entries_oldest_first_until_full() {
            var sink = new RingBufferSink(3);
            sink.Write(Line("a"));
            sink.Write(Line("b"));
            Assert.That(sink.Snapshot().ConvertAll(e => e.Message), Is.EqualTo(new[] { "a", "b" }));
        }

        [Test]
        public void Overwrites_the_oldest_when_full() {
            var sink = new RingBufferSink(3);
            foreach (var m in new[] { "a", "b", "c", "d", "e" }) sink.Write(Line(m));
            Assert.That(sink.Count, Is.EqualTo(3));
            Assert.That(sink.Snapshot().ConvertAll(e => e.Message), Is.EqualTo(new[] { "c", "d", "e" }));
        }

        [Test]
        public void Clear_empties_the_buffer() {
            var sink = new RingBufferSink(2);
            sink.Write(Line("a"));
            sink.Clear();
            Assert.That(sink.Snapshot(), Is.Empty);
            sink.Write(Line("b"));
            Assert.That(sink.Snapshot().ConvertAll(e => e.Message), Is.EqualTo(new[] { "b" }));
        }

        [Test]
        public void A_capacity_of_zero_is_rejected() {
            Assert.Throws<ArgumentOutOfRangeException>(() => new RingBufferSink(0));
        }
    }
}
