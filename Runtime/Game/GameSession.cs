using System;
using System.Collections.Generic;
using BBUnity.Combat;
using BBUnity.Identity;
using BBUnity.Pools;
using BBUnity.Tags;

namespace BBUnity {

    /// <summary>
    /// The session tier (Game Flow.md): everything that lives while a game is being played, created when a session starts
    /// and gone when it ends. Its <see cref="Lifetime"/> is a child of the game lifetime, so everything scoped to it (levels,
    /// entities, subscriptions, runs) goes with it. Reached as <c>Game.Session</c>; plain logic classes are given what they
    /// need and never reach for it. Services from a pack or a game type that Core cannot name are added with
    /// <see cref="Register{T}"/> and found with <see cref="Get{T}"/> (or an extension method in the pack's assembly).
    /// </summary>
    public sealed class GameSession {

        private readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();

        /// <param name="gameLifetime">The game lifetime; the session's lifetime is its child.</param>
        /// <param name="clockSource">Where the session clock gets its numbers (<see cref="UnityClockSource"/>, or a manual one for tests).</param>
        /// <param name="worldSeed">The seed keyed randomness and streams derive from.</param>
        /// <param name="sessionCounter">Different for each session of the same world, so streams differ between sessions.</param>
        public GameSession(Lifetime gameLifetime, IClockSource clockSource, ulong worldSeed, ulong sessionCounter = 0, ulong? cosmeticSeed = null, TagRegistry tags = null) {
            if (gameLifetime == null) throw new ArgumentNullException(nameof(gameLifetime));
            if (clockSource == null) throw new ArgumentNullException(nameof(clockSource));

            Lifetime = gameLifetime.CreateChild(LifetimeKind.Session);
            Clock = new GameClock(clockSource);
            Random = new RandomService(worldSeed, sessionCounter, cosmeticSeed);
            Identities = new IdentityRegistry();
            Ticks = new TickService(Clock);
            Movement = new BBUnity.Movement.MovementService(Ticks, Lifetime);
            Pools = new PoolService(Lifetime);
            Entities = new EntityQueryService(tags ?? new TagRegistry(), () => Spatial);

            // Until the Foundation components reach the session through a provider, they register with this one.
            IdentityRegistry.Current = Identities;
            Lifetime.OnEnd(Cleanup);
        }

        public Lifetime Lifetime { get; }

        public GameClock Clock { get; }

        public RandomService Random { get; }

        public IdentityRegistry Identities { get; }

        public TickService Ticks { get; }

        /// <summary>The one fixed-step loop for moving bodies, run in the Movement phase.</summary>
        public BBUnity.Movement.MovementService Movement { get; }

        /// <summary>Finds entities by tag, faction or distance. Entities register when their model is created.</summary>
        public EntityQueryService Entities { get; }

        /// <summary>The pools, with a session scope and a level scope. Their instances are destroyed when the session ends.</summary>
        public PoolService Pools { get; }

        /// <summary>
        /// Asks the world what is where (<see cref="ISpatialQuery"/>). A session uses the one registered with <see cref="Register{T}"/>
        /// (a test's stub), else the dimension's default from <see cref="SpatialQueryDefaults"/>, which it creates once.
        /// </summary>
        public ISpatialQuery Spatial {
            get {
                var query = Get<ISpatialQuery>();
                if (query != null) return query;

                var factory = SpatialQueryDefaults.Factory;
                if (factory == null) throw new InvalidOperationException("No spatial query is available. A dimension assembly (Unity.BBUnity.2D) provides one, or register one with Session.Register<ISpatialQuery>.");
                query = factory();
                Register(query);
                return query;
            }
        }

        /// <summary>What happened in combat: a ring buffer of entries, counters by scope and the hit traces. Made when the session starts.</summary>
        public BBUnity.Combat.Log.CombatLog CombatLog { get; internal set; }

        /// <summary>The rule that puts entities in combat (the <c>InCombat</c> tag). Made when the session starts.</summary>
        public BBUnity.Combat.CombatPresence CombatPresence { get; internal set; }

        /// <summary>The local players: which intent source and which entity each slot has. Made when the session starts.</summary>
        public BBUnity.Input.PlayerSlots Players { get; } = new BBUnity.Input.PlayerSlots();

        public bool IsEnded => Lifetime.IsEnded;

        /// <summary>Adds a service that a pack or game type provides. It is dropped when the session ends.</summary>
        public void Register<T>(T service) where T : class {
            if (service == null) throw new ArgumentNullException(nameof(service));
            if (IsEnded) throw new InvalidOperationException("The session has ended.");
            _services[typeof(T)] = service;
        }

        /// <summary>A registered service, or null if there is none.</summary>
        public T Get<T>() where T : class {
            object service;
            return _services.TryGetValue(typeof(T), out service) ? (T)service : null;
        }

        /// <summary>Ends the session: its lifetime ends, so everything scoped to it is released.</summary>
        public void End() {
            Lifetime.End();
        }

        private void Cleanup() {
            Entities.Clear();
            _services.Clear();
            Identities.Clear();
            if (IdentityRegistry.Current == Identities) IdentityRegistry.Current = null;
        }
    }
}
