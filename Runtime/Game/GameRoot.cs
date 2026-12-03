using System;
using BBUnity.Content;
using BBUnity.Controllers;
using BBUnity.Events;
using BBUnity.GameFlow;
using BBUnity.Identity;
using BBUnity.Tags;

namespace BBUnity {

    /// <summary>
    /// The game tier (Game Flow.md): what lives from launch to quit, found through the static <see cref="Game"/> facade. It
    /// holds the game lifetime, the event bus, the definition registry, the time controller (the sole owner of
    /// <c>Time.timeScale</c>), the pause service and the content service, and it starts and ends the one play session. Tests build their own and
    /// install it with <c>Game.Use</c>.
    /// </summary>
    public sealed class GameRoot {

        /// <param name="time">The time controller, or null for a root with no Unity time (a plain test).</param>
        public GameRoot(TimeController time = null, EventBus events = null, DefinitionRegistry definitions = null, ContentService content = null, DiagnosticsService diagnostics = null) {
            Diagnostics = diagnostics ?? new DiagnosticsService();
            Lifetime = Lifetime.CreateRoot(LifetimeKind.Game);
            Events = events ?? new EventBus();
            Definitions = definitions ?? new DefinitionRegistry();
            Time = time;
            Pause = new PauseService(time, Events);
            Input = new BBUnity.Input.InputService(Pause, Events);
            Tags = new TagRegistry();
            Content = content ?? new ContentService(new DirectContentProvider(), Events, Diagnostics.Log);
        }

        public Lifetime Lifetime { get; }

        /// <summary>The log, and later the rest of diagnostics. Built first, so every other service can report through it.</summary>
        public DiagnosticsService Diagnostics { get; }

        public EventBus Events { get; }

        public DefinitionRegistry Definitions { get; }

        /// <summary>The dense numbering of every tag. Filled from <see cref="Definitions"/> at load, after the packs (<c>Tags.AddFrom</c>); a tag first seen later is added when it is used.</summary>
        public TagRegistry Tags { get; }

        public TimeController Time { get; }

        public PauseService Pause { get; }

        /// <summary>The input contexts: what receives input now. Game-level, because menus need input too.</summary>
        public BBUnity.Input.InputService Input { get; }

        /// <summary>Finds, loads, counts and releases assets. Direct by default; the host passes another provider.</summary>
        public ContentService Content { get; }

        /// <summary>The play session in progress, or null.</summary>
        public GameSession Session { get; private set; }

        /// <summary>
        /// Starts a session. There is one at a time: a session already running is ended first. Publishes
        /// <see cref="SessionStarted"/>, and <see cref="SessionEnded"/> when this one ends.
        /// </summary>
        public GameSession StartSession(IClockSource clockSource, ulong worldSeed, ulong sessionCounter = 0, ulong? cosmeticSeed = null) {
            if (Lifetime.IsEnded) throw new InvalidOperationException("The game has shut down.");
            EndSession();

            var session = new GameSession(Lifetime, clockSource, worldSeed, sessionCounter, cosmeticSeed, Tags);
            Session = session;
            StartCombatServices(session);
            session.Lifetime.OnEnd(() => {
                if (Session == session) Session = null;
                Events.Publish(new SessionEnded());
            });
            Events.Publish(new SessionStarted(session));
            return session;
        }

        // The combat log and the rule that sets InCombat listen to the bus from the first hit, so they exist from the start of the session.
        private void StartCombatServices(GameSession session) {
            var settings = BBUnity.Core.BBUnitySettings.Load();
            var combat = settings != null ? settings.GetSection<BBUnity.Combat.CombatSettings>() : null;

            session.CombatLog = combat != null
                ? new BBUnity.Combat.Log.CombatLog(session, Events, combat.LogCapacity, combat.HitTraceCapacity, combat.ComboWindowSeconds)
                : new BBUnity.Combat.Log.CombatLog(session, Events);
            session.CombatPresence = new BBUnity.Combat.CombatPresence(session, Events);
            if (combat != null) session.CombatPresence.Configure(combat.InCombatTag, combat.InCombatExitSeconds);
        }

        /// <summary>Ends the session in progress, if any.</summary>
        public void EndSession() {
            var session = Session;
            if (session != null) session.End();
        }

        /// <summary>Ends the session and then the game lifetime.</summary>
        public void Shutdown() {
            Lifetime.End();
        }
    }
}
