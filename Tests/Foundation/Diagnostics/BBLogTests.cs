using System;
using System.Collections.Generic;
using BBUnity.Identity;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BBUnity.Diagnostics.Tests {
    public class BBLogTests {

        private sealed class ListSink : ILogSink {
            public readonly List<LogEntry> Entries = new List<LogEntry>();
            public void Write(in LogEntry entry) { Entries.Add(entry); }
        }

        private sealed class ThrowingSink : ILogSink {
            public void Write(in LogEntry entry) { throw new InvalidOperationException("sink broke"); }
        }

        private static readonly LogChannel Ai = new LogChannel("AI");
        private static readonly LogChannel Combat = new LogChannel("Combat");

        private BBLog _log;
        private ListSink _sink;

        [SetUp]
        public void SetUp() {
            _log = new BBLog(LogLevel.Warning);
            _sink = new ListSink();
            _log.AddSink(_sink);
        }

        [Test]
        public void Entries_below_the_minimum_level_are_dropped() {
            _log.Info(Ai, "quiet");
            _log.Warning(Ai, "loud");
            _log.Error(Ai, "louder");
            Assert.That(_sink.Entries.ConvertAll(e => e.Message), Is.EqualTo(new[] { "loud", "louder" }));
        }

        [Test]
        public void A_channel_level_overrides_the_minimum_in_both_directions() {
            _log.SetChannelLevel(Ai, LogLevel.Trace);
            _log.SetChannelLevel(Combat, LogLevel.Fatal);

            _log.Trace(Ai, "ai trace");
            _log.Error(Combat, "combat error");
            _log.Fatal(Combat, "combat fatal");
            _log.Info(new LogChannel("UI"), "ui info");

            Assert.That(_sink.Entries.ConvertAll(e => e.Message), Is.EqualTo(new[] { "ai trace", "combat fatal" }));
        }

        [Test]
        public void Clearing_a_channel_level_returns_it_to_the_minimum() {
            _log.SetChannelLevel(Ai, LogLevel.Trace);
            _log.ClearChannelLevel(Ai);
            _log.Trace(Ai, "gone");
            Assert.That(_sink.Entries, Is.Empty);
        }

        [Test]
        public void Channels_compare_by_name_ignoring_case() {
            _log.SetChannelLevel(new LogChannel("ai"), LogLevel.Trace);
            _log.Trace(Ai, "found");
            Assert.That(_sink.Entries.Count, Is.EqualTo(1));
            Assert.That(new LogChannel("ai"), Is.EqualTo(Ai));
        }

        [Test]
        public void None_switches_logging_off() {
            _log.MinimumLevel = LogLevel.None;
            _log.Fatal(Ai, "nothing");
            Assert.That(_sink.Entries, Is.Empty);
            Assert.That(_log.IsEnabled(Ai, LogLevel.Fatal), Is.False);
        }

        [Test]
        public void Format_overloads_format_the_message_and_carry_channel_and_level() {
            _log.Error(Ai, "{0} hit {1}", "Bat", 3);
            var entry = _sink.Entries[0];
            Assert.That(entry.Message, Is.EqualTo("Bat hit 3"));
            Assert.That(entry.Channel, Is.EqualTo(Ai));
            Assert.That(entry.Level, Is.EqualTo(LogLevel.Error));
        }

        [Test]
        public void Context_is_passed_to_the_sink() {
            var id = UniqueId.FromKey("test.enemy");
            _log.Log(Ai, LogLevel.Error, "with context", id);
            Assert.That(_sink.Entries[0].Context, Is.EqualTo(id));
        }

        [Test]
        public void A_removed_sink_receives_nothing() {
            _log.RemoveSink(_sink);
            _log.Error(Ai, "unseen");
            Assert.That(_sink.Entries, Is.Empty);
        }

        [Test]
        public void A_throwing_sink_does_not_stop_the_others() {
            var log = new BBLog(LogLevel.Info);
            var after = new ListSink();
            log.AddSink(new ThrowingSink());
            log.AddSink(after);

            using (var failures = new FailureCapture()) {
                log.Info(Ai, "still delivered");
                Assert.That(failures.Messages, Has.Some.Match("sink broke"));
            }

            Assert.That(after.Entries.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_call_below_the_active_level_allocates_nothing() {
            var log = new BBLog(LogLevel.Error);
            log.AddSink(new ListSink());
            var count = 7;
            AllocationAssert.AssertNoAllocations(() => {
                log.Info(Ai, "plain");
                log.Trace(Ai, "value {0}", count);
                log.Warning(Ai, "values {0} {1}", count, 2.5f);
                log.Log(Ai, LogLevel.Info, "no context");
            });
        }

        [Test]
        public void Unity_console_sink_writes_the_channel_and_level() {
            var written = new List<(LogType Type, string Text)>();
            var sink = new UnityConsoleSink((type, text) => written.Add((type, text)));
            sink.Write(new LogEntry(0, Ai, LogLevel.Info, "hello", default));
            sink.Write(new LogEntry(0, Ai, LogLevel.Warning, "careful", default));
            sink.Write(new LogEntry(0, Ai, LogLevel.Fatal, "broken", default));

            Assert.That(written, Is.EqualTo(new[] { (LogType.Log, "[AI] hello"), (LogType.Warning, "[AI] careful"), (LogType.Error, "[AI] broken") }));
        }
    }
}
