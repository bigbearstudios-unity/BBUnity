using BBUnity.Events;
using BBUnity.Identity;

namespace BBUnity.Combat {

    /// <summary>
    /// A hit reached a receiver and was dealt with: it landed (with whatever damage it did, which may be none), or an interceptor took it. Published
    /// on the game bus by the receiver, so it only follows hits the team rules allowed. The combat log, the combat presence rule and the debugger read it.
    /// </summary>
    public readonly struct HitResolved : IGameEvent {

        public HitResolved(UniqueId entity, UniqueId attacker, in HitInfo hit, DamageResult result) {
            Entity = entity;
            Attacker = attacker;
            Hit = hit;
            Result = result;
        }

        /// <summary>The receiver.</summary>
        public UniqueId Entity { get; }

        /// <summary>The attacker, or blank when the hit had none.</summary>
        public UniqueId Attacker { get; }

        public HitInfo Hit { get; }

        /// <summary>What the hit did: each statistic's raw, mitigated, absorbed and taken amounts, and whether it was intercepted.</summary>
        public DamageResult Result { get; }

        public bool Intercepted => Result != null && Result.Intercepted;
    }

    /// <summary>A hit was refused by the team rules before it reached the receiver (self damage, friendly fire, a truce, a protected neutral).</summary>
    public readonly struct HitRefused : IGameEvent {

        public HitRefused(UniqueId entity, UniqueId attacker, UniqueId action, HitRefusal reason, Relation relation) {
            Entity = entity;
            Attacker = attacker;
            Action = action;
            Reason = reason;
            Relation = relation;
        }

        /// <summary>The receiver that was not hit.</summary>
        public UniqueId Entity { get; }

        public UniqueId Attacker { get; }

        public UniqueId Action { get; }

        public HitRefusal Reason { get; }

        public Relation Relation { get; }
    }

    /// <summary>An entity died. Published by the death handling (Phase 7) with the entity that killed it, if any; the combat log counts kills and deaths from it and combat presence releases the dead entity's opponents.</summary>
    public readonly struct EntityDied : IGameEvent {

        public EntityDied(UniqueId entity, UniqueId killer) {
            Entity = entity;
            Killer = killer;
        }

        public UniqueId Entity { get; }

        public UniqueId Killer { get; }
    }

    /// <summary>An entity gained its first <c>InCombat</c> count (from any source).</summary>
    public readonly struct CombatStarted : IGameEvent {

        public CombatStarted(UniqueId entity) { Entity = entity; }

        public UniqueId Entity { get; }
    }

    /// <summary>An entity lost its last <c>InCombat</c> count.</summary>
    public readonly struct CombatEnded : IGameEvent {

        public CombatEnded(UniqueId entity) { Entity = entity; }

        public UniqueId Entity { get; }
    }
}
