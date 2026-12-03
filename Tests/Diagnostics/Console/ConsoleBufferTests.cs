using System;
using System.Collections.Generic;
using BBUnity.Diagnostics;
using BBUnity.Diagnostics.Console;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Tests {

    public class ConsoleBufferTests {

        private static readonly LogChannel Ai = new LogChannel("AI");

        private Application.LogCallback _callback;

        private ConsoleBuffer Make(int capacity = 100) {
            return new ConsoleBuffer(capacity, c => _callback += c, c => _callback -= c);
        }

        private void FromUnity(string text, LogType type = LogType.Log, string stack = "") {
            _callback?.Invoke(text, stack, type);
        }

        private static BBLog LogInto(ConsoleBuffer buffer, Action<LogType, string> unityConsole) {
            var log = new BBLog(LogLevel.Trace);
            log.AddSink(new ConsoleBufferSink(buffer, unityConsole != null));
            if (unityConsole != null) log.AddSink(new UnityConsoleSink(unityConsole));
            return log;
        }

        [Test]
        public void A_plain_unity_log_is_held_with_the_unity_channel_and_its_level() {
            var buffer = Make();
            buffer.Install();
            FromUnity("hello");
            FromUnity("careful", LogType.Warning);
            FromUnity("broken", LogType.Error, "Foo:Bar () (at Assets/Foo.cs:3)");
            FromUnity("thrown", LogType.Exception);

            var entries = buffer.Snapshot();
            Assert.That(entries.Count, Is.EqualTo(4));
            Assert.That(entries[0].Channel, Is.EqualTo(ConsoleEntry.UnityChannel));
            Assert.That(entries[0].Level, Is.EqualTo(LogLevel.Info));
            Assert.That(entries[1].Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(entries[2].Level, Is.EqualTo(LogLevel.Error));
            Assert.That(entries[2].StackTrace, Does.Contain("Foo.cs:3"));
            Assert.That(entries[3].IsException, Is.True);
            Assert.That(entries[3].Source, Is.EqualTo(ConsoleSource.Unity));
        }

        [Test]
        public void Nothing_is_heard_before_install_or_after_dispose() {
            var buffer = Make();
            FromUnity("before");
            buffer.Install();
            buffer.Install();
            FromUnity("during");
            buffer.Dispose();
            FromUnity("after");

            var entries = buffer.Snapshot();
            Assert.That(entries.Count, Is.EqualTo(1));
            Assert.That(entries[0].Message, Is.EqualTo("during"));
        }

        [Test]
        public void A_bblog_line_is_held_once_with_its_channel_even_when_unity_echoes_it() {
            var buffer = Make();
            buffer.Install();
            var log = LogInto(buffer, (type, text) => FromUnity(text, type, "Foo:Bar () (at Assets/Foo.cs:9)"));

            log.Warning(Ai, "lost the player");

            var entries = buffer.Snapshot();
            Assert.That(entries.Count, Is.EqualTo(1));
            Assert.That(entries[0].Channel, Is.EqualTo("AI"));
            Assert.That(entries[0].Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(entries[0].Message, Is.EqualTo("lost the player"));
            Assert.That(entries[0].Source, Is.EqualTo(ConsoleSource.BBLog));
        }

        [Test]
        public void The_echo_gives_a_bblog_line_the_stack_trace_unity_reported() {
            var buffer = Make();
            buffer.Install();
            var log = LogInto(buffer, (type, text) => FromUnity(text, type, "Foo:Bar () (at Assets/Foo.cs:9)"));

            log.Error(Ai, "failed");

            Assert.That(buffer.Snapshot()[0].StackTrace, Does.Contain("Assets/Foo.cs:9"));
        }

        [Test]
        public void Repeated_identical_bblog_lines_each_match_their_own_echo() {
            var buffer = Make();
            buffer.Install();
            var log = LogInto(buffer, (type, text) => FromUnity(text, type));

            log.Info(Ai, "same");
            log.Info(Ai, "same");
            log.Info(Ai, "same");

            Assert.That(buffer.Count, Is.EqualTo(3));
        }

        [Test]
        public void A_plain_unity_log_with_the_same_text_as_an_earlier_bblog_line_is_still_held() {
            var buffer = Make();
            buffer.Install();
            var log = LogInto(buffer, (type, text) => FromUnity(text, type));

            log.Info(Ai, "same");
            FromUnity("[AI] same");

            Assert.That(buffer.Count, Is.EqualTo(2));
            Assert.That(buffer.Snapshot()[1].Source, Is.EqualTo(ConsoleSource.Unity));
        }

        [Test]
        public void A_log_with_no_unity_console_is_held_without_waiting_for_an_echo() {
            var buffer = Make();
            buffer.Install();
            var log = LogInto(buffer, null);

            log.Info(Ai, "quiet");
            FromUnity("[AI] quiet");

            Assert.That(buffer.Count, Is.EqualTo(2));
        }

        [Test]
        public void The_buffer_keeps_only_the_newest_lines_up_to_its_capacity() {
            var buffer = Make(3);
            buffer.Install();
            for (var i = 1; i <= 5; i++) FromUnity("line " + i);

            var entries = buffer.Snapshot();
            Assert.That(entries.Count, Is.EqualTo(3));
            Assert.That(entries[0].Message, Is.EqualTo("line 3"));
            Assert.That(entries[2].Message, Is.EqualTo("line 5"));
            Assert.That(entries[0].Id, Is.LessThan(entries[2].Id));
        }

        [Test]
        public void Version_changes_when_a_line_is_added_or_the_buffer_is_cleared() {
            var buffer = Make();
            buffer.Install();
            var start = buffer.Version;
            FromUnity("one");
            var afterAdd = buffer.Version;
            buffer.Clear();

            Assert.That(afterAdd, Is.Not.EqualTo(start));
            Assert.That(buffer.Version, Is.Not.EqualTo(afterAdd));
            Assert.That(buffer.Count, Is.EqualTo(0));
        }

        [Test]
        public void Restored_lines_come_before_those_logged_since_and_ids_stay_in_order() {
            var buffer = Make();
            buffer.Install();
            FromUnity("new");
            var saved = new List<ConsoleEntry> {
                new ConsoleEntry(1, 1.0, "AI", LogLevel.Info, "old one", "", ConsoleSource.BBLog, false, default),
                new ConsoleEntry(2, 2.0, "AI", LogLevel.Info, "old two", "", ConsoleSource.BBLog, false, default),
            };

            buffer.Restore(saved);

            var entries = buffer.Snapshot();
            Assert.That(entries.Count, Is.EqualTo(3));
            Assert.That(entries[0].Message, Is.EqualTo("old one"));
            Assert.That(entries[2].Message, Is.EqualTo("new"));
            Assert.That(entries[0].Id, Is.LessThan(entries[1].Id));
            Assert.That(entries[1].Id, Is.LessThan(entries[2].Id));
        }

        [Test]
        public void A_compiler_error_is_held_on_its_own_channel_and_can_open_its_source() {
            var buffer = Make();
            buffer.AddCompilerMessage(LogLevel.Error, "Assets/Foo.cs(12,5): error CS0103: The name 'x' does not exist", "Assets/Foo.cs", 12);

            var entry = buffer.Snapshot()[0];
            Assert.That(entry.Channel, Is.EqualTo(ConsoleEntry.CompilerChannel));
            Assert.That(entry.Source, Is.EqualTo(ConsoleSource.Compiler));
            Assert.That(entry.Level, Is.EqualTo(LogLevel.Error));
            Assert.That(StackTraceParser.TryFindSource(entry.StackTrace, out var frame), Is.True);
            Assert.That(frame.Path, Is.EqualTo("Assets/Foo.cs"));
            Assert.That(frame.Line, Is.EqualTo(12));
        }

        [Test]
        public void A_compiler_message_without_a_file_has_no_source() {
            var buffer = Make();
            buffer.AddCompilerMessage(LogLevel.Warning, "something general", null, 0);
            Assert.That(buffer.Snapshot()[0].StackTrace, Is.Empty);
        }

        [Test]
        public void A_new_compilation_removes_only_the_compiler_lines() {
            var buffer = Make();
            buffer.Install();
            FromUnity("before");
            buffer.AddCompilerMessage(LogLevel.Error, "old error", "Assets/Foo.cs", 1);
            buffer.Add(new LogEntry(1.0, Ai, LogLevel.Info, "between", default), false);
            buffer.AddCompilerMessage(LogLevel.Warning, "old warning", "Assets/Foo.cs", 2);
            FromUnity("after");

            buffer.RemoveCompilerMessages();

            var messages = buffer.Snapshot().ConvertAll(entry => entry.Message);
            Assert.That(messages, Is.EqualTo(new List<string> { "before", "between", "after" }));
        }

        [Test]
        public void Removing_compiler_lines_when_there_are_none_changes_nothing() {
            var buffer = Make();
            buffer.Add(new LogEntry(1.0, Ai, LogLevel.Info, "one", default), false);
            var version = buffer.Version;
            buffer.RemoveCompilerMessages();
            Assert.That(buffer.Version, Is.EqualTo(version));
            Assert.That(buffer.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_compiler_message_that_unity_also_logs_is_not_held_twice() {
            var buffer = Make();
            buffer.Install();
            buffer.AddCompilerMessage(LogLevel.Error, "Assets/Foo.cs(1,1): error CS1002: ; expected", "Assets/Foo.cs", 1);
            FromUnity("Assets/Foo.cs(1,1): error CS1002: ; expected", LogType.Error);
            Assert.That(buffer.Count, Is.EqualTo(1));
        }

        [Test]
        public void The_default_diagnostics_share_the_history_and_a_handed_in_log_has_none() {
            var diagnostics = new DiagnosticsService();
            Assert.That(diagnostics.History, Is.SameAs(ConsoleBuffer.Shared));
            Assert.That(new DiagnosticsService(new BBLog()).History, Is.Null);
        }
    }
}
