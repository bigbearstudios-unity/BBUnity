using System;
using System.Collections.Generic;
using BBUnity.Combat;
using BBUnity.Diagnostics;

namespace BBUnity.TestSupport {

    /// <summary>
    /// A game and a play session for a test, in one line: <c>using (var game = TestGame.Create()) { ... }</c>. It installs a
    /// <see cref="GameRoot"/> as <c>Game</c>'s root, starts a <see cref="GameSession"/> on a fake clock with a fixed seed
    /// (so results repeat), and puts everything back when disposed: the session and game lifetimes end and the root that
    /// was installed before is restored. Time moves only when the test says so (<see cref="Tick"/>, <see cref="Frame"/>,
    /// <see cref="Advance"/>). It has no Unity time controller, so it never touches <c>Time.timeScale</c>.
    /// </summary>
    public sealed class TestGame : IDisposable {

        public const ulong DefaultSeed = 12345UL;

        private readonly GameRoot _previous;
        private readonly FailureCapture _failures;
        private bool _disposed;

        private TestGame(ManualClockSource clock, GameRoot root, GameSession session, GameRoot previous, NullSpatialQuery spatial, RingBufferSink logged, FailureCapture failures) {
            Logged = logged;
            _failures = failures;
            Spatial = spatial;
            ClockSource = clock;
            Root = root;
            Session = session;
            _previous = previous;
        }

        /// <param name="seed">The world seed. The same seed gives the same keyed rolls and streams in every run.</param>
        /// <param name="fixedDelta">Seconds in one fixed tick.</param>
        /// <param name="frameDelta">Seconds in one frame.</param>
        /// <param name="startSession">False for a game with no session yet (a menu test), which the test starts with <c>Root.StartSession</c>.</param>
        public static TestGame Create(ulong seed = DefaultSeed, float fixedDelta = 0.02f, float frameDelta = 1f / 60f, bool startSession = true) {
            var previous = Game.HasRoot ? Game.Root : null;
            var clock = new ManualClockSource(frameDelta, fixedDelta);
            // Silent by default: the log's level is None, so nothing reaches the console. A test that wants the output
            // raises Root.Diagnostics.Log.MinimumLevel; the capture holds whatever passes the level.
            var logged = new RingBufferSink();
            var log = new BBLog(LogLevel.None);
            log.AddSink(logged);
            var failures = new FailureCapture();
            var root = new GameRoot(diagnostics: new DiagnosticsService(log));
            Game.Use(root);
            var session = startSession ? root.StartSession(clock, seed, 1, seed) : null;
            var spatial = new NullSpatialQuery();
            // The null dimension answers spatial questions from a list, so a test needs no physics.
            if (session != null) { session.Register<ISpatialQuery>(spatial); }
            return new TestGame(clock, root, session, previous, spatial, logged, failures);
        }

        public GameRoot Root { get; }

        /// <summary>The log of this game. Silent until a test raises <c>Root.Diagnostics.Log.MinimumLevel</c>.</summary>
        public BBLog Log => Root.Diagnostics.Log;

        /// <summary>What the log took in, to assert on. Empty while the level is None, so raise it before the code under test runs.</summary>
        public RingBufferSink Logged { get; }

        /// <summary>The messages of <see cref="Logged"/>, oldest first.</summary>
        public List<string> LoggedMessages() {
            return Logged.Snapshot().ConvertAll(entry => entry.Message);
        }

        /// <summary>
        /// What the Foundation reported through <see cref="FailureHook"/> (a throwing handler or sink, a duplicate id), as
        /// messages, so a test that provokes one asserts on it instead of the console.
        /// </summary>
        public List<string> Failures => _failures.Messages;

        /// <summary>The null dimension the session's <c>Spatial</c> uses: add bodies to it to give a test something to find.</summary>
        public NullSpatialQuery Spatial { get; }

        /// <summary>The session, or null if the game was created without one.</summary>
        public GameSession Session { get; }

        /// <summary>The fake clock source: change its deltas to simulate a pause (frame delta 0) or a slow frame.</summary>
        public ManualClockSource ClockSource { get; }

        /// <summary>Runs fixed ticks through the session's tick service.</summary>
        public void Tick(int count = 1) {
            for (var i = 0; i < count; i++) Session.Ticks.RunFixedTick();
        }

        /// <summary>Runs frames (game time advances and the presentation phase runs).</summary>
        public void Frame(int count = 1) {
            for (var i = 0; i < count; i++) Session.Ticks.RunFrame();
        }

        /// <summary>
        /// Runs the fixed ticks that cover this many seconds, one frame per tick. Each of those frames lasts as long as a
        /// tick, so game time and the ticks stay together. A frame delta of zero (a pause) is left as it is.
        /// </summary>
        public void Advance(float seconds) {
            var ticks = (int)Math.Ceiling(seconds / ClockSource.FixedDelta);
            var frameDelta = ClockSource.FrameDelta;
            if (frameDelta > 0f) ClockSource.FrameDelta = ClockSource.FixedDelta;
            try {
                for (var i = 0; i < ticks; i++) {
                    Session.Ticks.RunFrame();
                    Session.Ticks.RunFixedTick();
                }
            } finally {
                ClockSource.FrameDelta = frameDelta;
            }
        }

        public void Dispose() {
            if (_disposed) return;
            _disposed = true;
            Root.Shutdown();
            _failures.Dispose();
            if (_previous != null) Game.Use(_previous);
            else Game.Reset();
        }
    }
}
