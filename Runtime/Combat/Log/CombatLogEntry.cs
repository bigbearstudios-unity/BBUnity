using System;
using BBUnity.Identity;

namespace BBUnity.Combat.Log {

    /// <summary>What a combat log line records.</summary>
    public enum CombatLogKind {
        /// <summary>A hit landed on its receiver (it may have done no damage).</summary>
        Hit,
        /// <summary>An interceptor (a parry, a block) took a hit.</summary>
        Blocked,
        /// <summary>The team rules refused a hit before it reached the receiver.</summary>
        Refused,
        /// <summary>A statistic was restored (a heal).</summary>
        Healed,
        /// <summary>An entity died.</summary>
        Died,
        /// <summary>A status effect was applied.</summary>
        StatusApplied,
        /// <summary>An action was used.</summary>
        ActionUsed,
        /// <summary>A knockback moved an entity.</summary>
        Knockback
    }

    [Flags]
    public enum CombatLogFlags {
        None = 0,
        Critical = 1,
        /// <summary>The receiver and attacker are friends (the hit got through by friendly fire, or was refused for it).</summary>
        FriendlyFire = 2,
        /// <summary>Damage over time, not a hit to react to.</summary>
        Indirect = 4,
        /// <summary>The hit took the receiver past what it had left.</summary>
        Overkill = 8
    }

    /// <summary>
    /// One line of the combat log: a fixed-size record, so the ring buffer writes it with no allocation and builds no text (a UI turns it into a
    /// line when asked). <see cref="Raw"/> is the damage before mitigation and <see cref="Dealt"/> what the receiver actually lost.
    /// </summary>
    public readonly struct CombatLogEntry {

        public CombatLogEntry(double time, CombatLogKind kind, UniqueId source, UniqueId target, UniqueId action, float raw, float mitigated, float dealt, float overkill,
                              CombatLogFlags flags = CombatLogFlags.None, HitRefusal refusal = HitRefusal.None) {
            Time = time;
            Kind = kind;
            Source = source;
            Target = target;
            Action = action;
            Raw = raw;
            Mitigated = mitigated;
            Dealt = dealt;
            Overkill = overkill;
            Flags = flags;
            Refusal = refusal;
        }

        /// <summary>Game time, in seconds, from the session clock.</summary>
        public double Time { get; }

        public CombatLogKind Kind { get; }

        /// <summary>The attacker, healer, applier or killer; blank when there is none.</summary>
        public UniqueId Source { get; }

        /// <summary>The receiver, or the entity the line is about.</summary>
        public UniqueId Target { get; }

        public UniqueId Action { get; }

        /// <summary>Damage before mitigation, summed over the statistics hit. For a heal, the amount restored.</summary>
        public float Raw { get; }

        /// <summary>Damage after the mitigation steps, before the damage order.</summary>
        public float Mitigated { get; }

        /// <summary>What the receiver lost, shields included.</summary>
        public float Dealt { get; }

        public float Overkill { get; }

        public CombatLogFlags Flags { get; }

        /// <summary>For a refused hit, why.</summary>
        public HitRefusal Refusal { get; }

        public bool Has(CombatLogFlags flag) { return (Flags & flag) != 0; }
    }
}
