using System;
using BBUnity.Diagnostics;
using BBUnity.TestSupport;
using NUnit.Framework;

namespace BBUnity.Tests {
    public class DiagnosticsServiceTests {

        private static readonly LogChannel Test = new LogChannel("Test");

        [Test]
        public void A_test_game_is_silent_and_logs_nothing_by_default() {
            using (var game = TestGame.Create()) {
                game.Log.Warning(Test, "never shown");
                Assert.That(game.Log.MinimumLevel, Is.EqualTo(LogLevel.None));
                Assert.That(game.Logged.Count, Is.EqualTo(0));
            }
        }

        [Test]
        public void Raising_the_level_lets_the_capture_hold_what_a_system_logged() {
            using (var game = TestGame.Create()) {
                game.Log.MinimumLevel = LogLevel.Warning;
                Game.Log.Warning(Test, "value {0} and {1}", 3, "x");
                Game.Log.Info(Test, "below the level");

                var entries = game.Logged.Snapshot();
                Assert.That(entries.Count, Is.EqualTo(1));
                Assert.That(entries[0].Channel, Is.EqualTo(Test));
                Assert.That(entries[0].Message, Is.EqualTo("value 3 and x"));
            }
        }

        [Test]
        public void Game_diagnostics_is_the_log_of_the_installed_root() {
            using (var game = TestGame.Create()) {
                Assert.That(Game.Diagnostics.Log, Is.SameAs(game.Log));
                Assert.That(Game.Log, Is.SameAs(game.Log));
            }
        }

        [Test]
        public void With_no_root_the_log_still_works_through_a_console_fallback() {
            var previous = Game.HasRoot ? Game.Root : null;
            Game.Reset();
            try {
                Assert.That(Game.Log, Is.Not.Null);
                Assert.That(Game.Log, Is.SameAs(Game.Log));
            }
            finally {
                if (previous != null) { Game.Use(previous); }
            }
        }

        [Test]
        public void A_test_game_captures_a_throwing_handler_instead_of_the_console() {
            using (var game = TestGame.Create()) {
                game.Root.Events.Subscribe<Ping>(game.Root.Lifetime, e => throw new InvalidOperationException("handler broke"));
                game.Root.Events.Publish(new Ping());

                Assert.That(game.Failures, Has.Some.Match("handler broke"));
            }
        }

        [Test]
        public void A_test_game_puts_the_failure_hooks_back_when_disposed() {
            var onException = FailureHook.OnException;
            var onError = FailureHook.OnError;
            using (TestGame.Create()) {
                Assert.That(FailureHook.OnException, Is.Not.EqualTo(onException));
            }
            Assert.That(FailureHook.OnException, Is.EqualTo(onException));
            Assert.That(FailureHook.OnError, Is.EqualTo(onError));
        }

        [Test]
        public void A_throwing_sink_reaches_the_failure_hook() {
            using (var failures = new FailureCapture()) {
                var log = new BBLog(LogLevel.Info);
                log.AddSink(new ThrowingSink());
                log.Info(Test, "x");
                Assert.That(failures.Messages, Has.Some.Match("sink broke"));
            }
        }

        private struct Ping : BBUnity.Events.IGameEvent { }

        private sealed class ThrowingSink : ILogSink {
            public void Write(in LogEntry entry) { throw new InvalidOperationException("sink broke"); }
        }
    }
}
