using System;
using BBUnity.Content;
using BBUnity.Controllers;
using BBUnity.Events;
using BBUnity.GameFlow;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity {

    /// <summary>
    /// The one way to reach a service: <c>Game.Events</c> for a game-level one, <c>Game.Session.Clock</c> for a
    /// session-level one (the table is in Game Flow.md). It forwards to a <see cref="GameRoot"/>, which a test replaces with
    /// <see cref="Use"/> and clears with <see cref="Reset"/>; the root also resets itself on startup, so a fast play mode
    /// with no domain reload keeps no stale services.
    /// <para>
    /// Plain logic classes never touch <c>Game</c>: they are given what they need, so a unit test needs no root. It is for
    /// components, controllers and the edges of outcomes. <c>Game.Session</c> exists only during a play session and fails
    /// fast, with a message that says so, when there is none (<see cref="HasSession"/> and <see cref="TryGetSession"/> ask first).
    /// </para>
    /// </summary>
    public static class Game {

        private static GameRoot _root;
        private static BBUnity.Diagnostics.BBLog _fallbackLog;

        public static bool HasRoot => _root != null;

        /// <summary>The root behind the facade. For the host and for tests; gameplay code uses the members below.</summary>
        public static GameRoot Root {
            get {
                if (_root == null) throw new InvalidOperationException("There is no Game root. The game has not started (or Game.Reset was called). Tests install one with Game.Use.");
                return _root;
            }
        }

        public static Lifetime Lifetime => Root.Lifetime;

        public static EventBus Events => Root.Events;

        public static DefinitionRegistry Definitions => Root.Definitions;

        /// <summary>The numbering of tags, so entity tag sets are bitsets.</summary>
        public static BBUnity.Tags.TagRegistry Tags => Root.Tags;

        /// <summary>The time controller, the sole owner of <c>Time.timeScale</c>.</summary>
        public static TimeController Time => Root.Time;

        /// <summary>The only owner of pause requests.</summary>
        public static PauseService Pause => Root.Pause;

        /// <summary>The input contexts (what receives input now).</summary>
        public static BBUnity.Input.InputService Input => Root.Input;

        /// <summary>Loads and releases assets; every load has an owner.</summary>
        public static ContentService Content => Root.Content;

        public static DiagnosticsService Diagnostics => Root.Diagnostics;

        /// <summary>
        /// The log, for scene components. Unlike the other members it works with no root (a component in a scene opened on
        /// its own, an edit-mode check), falling back to a console log, so a warning is never lost to a missing service.
        /// </summary>
        public static BBUnity.Diagnostics.BBLog Log {
            get {
                if (_root != null) return _root.Diagnostics.Log;
                if (_fallbackLog == null) {
                    _fallbackLog = new BBUnity.Diagnostics.BBLog();
                    _fallbackLog.AddSink(new BBUnity.Diagnostics.UnityConsoleSink());
                }
                return _fallbackLog;
            }
        }

        public static bool HasSession => _root != null && _root.Session != null;

        /// <summary>The play session in progress. Throws if there is none; ask <see cref="HasSession"/> first when that is possible.</summary>
        public static GameSession Session {
            get {
                var session = Root.Session;
                if (session == null) throw new InvalidOperationException("Game.Session was used with no play session running. Session services exist only between a session starting and ending; check Game.HasSession first.");
                return session;
            }
        }

        public static bool TryGetSession(out GameSession session) {
            session = _root != null ? _root.Session : null;
            return session != null;
        }

        /// <summary>Installs a root (a test's own, or the host's). Replaces any root already there without shutting it down.</summary>
        public static void Use(GameRoot root) {
            _root = root ?? throw new ArgumentNullException(nameof(root));
        }

        /// <summary>Forgets the root. Does not shut it down; whoever created it does.</summary>
        public static void Reset() {
            _root = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnStartup() {
            _root = null;
            IdentityRegistry.Current = null;
        }
    }
}
