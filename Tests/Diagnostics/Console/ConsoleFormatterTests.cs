using System.Collections.Generic;
using BBUnity.Diagnostics;
using BBUnity.Diagnostics.Console;
using NUnit.Framework;

namespace BBUnity.Tests {

    public class ConsoleFormatterTests {

        private const string Stack =
            "UnityEngine.Debug:LogError (object)\n" +
            "BBUnity.Diagnostics.UnityConsoleSink:WriteToConsole (UnityEngine.LogType,string) (at Packages/BBUnity/Runtime/Foundation/Diagnostics/UnityConsoleSink.cs:45)\n" +
            "BBUnity.Statistics.StatisticState:Get (BBUnity.Statistics.StatisticDefinition) (at Packages/BBUnity/Runtime/Statistics/StatisticState.cs:88)\n" +
            "VampireEmpire.Player:Hit () (at Assets/Scripts/Player.cs:12)\n" +
            "UnityEngine.Events.UnityEvent:Invoke ()\n";

        private static long _id;

        private static ConsoleEntry Entry(string channel, LogLevel level, string message, string stack = "") {
            return new ConsoleEntry(++_id, 1.5, channel, level, message, stack, ConsoleSource.BBLog, false, default);
        }

        [Test]
        public void Compact_writes_channel_and_message_with_a_letter_for_problems() {
            var text = new CompactConsoleFormatter().Format(new[] {
                Entry("AI", LogLevel.Info, "hello"),
                Entry("Content", LogLevel.Warning, "careful"),
                Entry("Stats", LogLevel.Error, "broken"),
            });

            Assert.That(text, Is.EqualTo("[AI] hello\nW [Content] careful\nE [Stats] broken\n".Replace("\n", System.Environment.NewLine)));
        }

        [Test]
        public void Compact_counts_repeats_once_and_keeps_the_first_position() {
            var text = new CompactConsoleFormatter().Format(new[] {
                Entry("AI", LogLevel.Info, "same"),
                Entry("AI", LogLevel.Info, "other"),
                Entry("AI", LogLevel.Info, "same"),
                Entry("AI", LogLevel.Info, "same"),
            });

            Assert.That(text, Does.Contain("[AI] same ×3"));
            Assert.That(text.IndexOf("same"), Is.LessThan(text.IndexOf("other")));
        }

        [Test]
        public void Compact_keeps_only_the_first_useful_frames_under_an_error() {
            var text = new CompactConsoleFormatter().Format(new[] { Entry("Stats", LogLevel.Error, "boom", Stack) });

            Assert.That(text, Does.Contain("at StatisticState.Get (StatisticState.cs:88)"));
            Assert.That(text, Does.Contain("at Player.Hit (Player.cs:12)"));
            Assert.That(text, Does.Not.Contain("UnityConsoleSink"));
            Assert.That(text, Does.Not.Contain("Debug:LogError"));
        }

        [Test]
        public void Compact_leaves_stack_frames_off_info_lines_and_timestamps_are_optional() {
            var plain = new CompactConsoleFormatter().Format(new[] { Entry("AI", LogLevel.Info, "x", Stack) });
            var stamped = new CompactConsoleFormatter(new CompactOptions { Timestamps = true }).Format(new[] { Entry("AI", LogLevel.Info, "x") });

            Assert.That(plain, Does.Not.Contain("at "));
            Assert.That(stamped, Does.StartWith("[1.5s] [AI] x"));
        }

        [Test]
        public void Compact_options_can_keep_every_frame_and_the_raw_form() {
            var text = new CompactConsoleFormatter(new CompactOptions { SkipPlumbingFrames = false, ShortFrames = false, ErrorStackFrames = 10 })
                .Format(new[] { Entry("Stats", LogLevel.Error, "boom", Stack) });

            Assert.That(text, Does.Contain("UnityEngine.Debug:LogError (object)"));
            Assert.That(text, Does.Contain("(at Assets/Scripts/Player.cs:12)"));
        }

        [Test]
        public void The_failures_formatter_drops_info_and_keeps_more_frames() {
            IConsoleFormatter failures = null;
            foreach (var formatter in ConsoleFormatters.All) if (formatter.Name == "Failures only") failures = formatter;

            var text = failures.Format(new[] { Entry("AI", LogLevel.Info, "noise"), Entry("Stats", LogLevel.Error, "boom", Stack) });

            Assert.That(failures, Is.Not.Null);
            Assert.That(text, Does.Not.Contain("noise"));
            Assert.That(text, Does.Contain("E [Stats] boom"));
        }

        [Test]
        public void The_full_formatter_keeps_time_level_and_the_whole_stack() {
            var text = new FullConsoleFormatter().Format(new[] { Entry("Stats", LogLevel.Error, "boom", Stack) });

            Assert.That(text, Does.Contain("[1.500s] Error [Stats] boom"));
            Assert.That(text, Does.Contain("UnityEngine.Debug:LogError (object)"));
            Assert.That(text, Does.Contain("Assets/Scripts/Player.cs:12"));
        }

        [Test]
        public void The_first_listed_formatter_is_compact_and_every_formatter_has_a_name() {
            Assert.That(ConsoleFormatters.All[0].Name, Is.EqualTo("Compact"));
            foreach (var formatter in ConsoleFormatters.All) Assert.That(formatter.Name, Is.Not.Empty);
        }

        [Test]
        public void Compact_is_shorter_than_full_for_the_same_lines() {
            var entries = new List<ConsoleEntry>();
            for (var i = 0; i < 5; i++) entries.Add(Entry("Stats", LogLevel.Error, "boom", Stack));

            Assert.That(new CompactConsoleFormatter().Format(entries).Length, Is.LessThan(new FullConsoleFormatter().Format(entries).Length / 3));
        }

        // ---- Stack trace parser -----------------------------------------------------------------------------------

        [Test]
        public void The_parser_reads_unity_editor_frames_and_finds_the_first_user_source() {
            var frames = StackTraceParser.Parse(Stack);

            Assert.That(frames.Count, Is.EqualTo(5));
            Assert.That(frames[2].Path, Is.EqualTo("Packages/BBUnity/Runtime/Statistics/StatisticState.cs"));
            Assert.That(frames[2].Line, Is.EqualTo(88));
            Assert.That(frames[4].HasSource, Is.False);
            Assert.That(StackTraceParser.TryFindSource(Stack, out var first), Is.True);
            Assert.That(first.Path, Is.EqualTo("Packages/BBUnity/Runtime/Statistics/StatisticState.cs"));
        }

        [Test]
        public void The_parser_reads_exception_style_frames_and_keeps_unknown_lines() {
            var frame = StackTraceParser.ParseLine("  at Foo.Bar.Baz (System.Int32 x) [0x00012] in /Users/me/Proj/Assets/Foo.cs:42");
            var unknown = StackTraceParser.ParseLine("something unexpected");

            Assert.That(frame.Method, Is.EqualTo("Foo.Bar.Baz"));
            Assert.That(frame.Line, Is.EqualTo(42));
            Assert.That(unknown.HasSource, Is.False);
            Assert.That(unknown.Raw, Is.EqualTo("something unexpected"));
        }

        [Test]
        public void An_empty_trace_has_no_frames_and_no_source() {
            Assert.That(StackTraceParser.Parse(string.Empty), Is.Empty);
            Assert.That(StackTraceParser.TryFindSource(null, out _), Is.False);
        }
    }
}
