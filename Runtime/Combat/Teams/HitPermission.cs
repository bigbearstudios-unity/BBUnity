namespace BBUnity.Combat {

    /// <summary>Why a hit was refused, for the combat log and the debugger.</summary>
    public enum HitRefusal {
        None,

        /// <summary>The attacker is the receiver and the action does not allow self damage.</summary>
        SelfDamageNotAllowed,

        /// <summary>The two are friends and friendly fire is off for this hit.</summary>
        FriendlyFireOff,

        /// <summary>The team pair's row forbids hits between them.</summary>
        PairForbids,

        /// <summary>The receiver is neutral and the rules protect neutral entities.</summary>
        NeutralProtected,
    }

    /// <summary>The answer of <see cref="CombatRelations.CanHit"/>: whether the hit may land, why not if it may not, and how much of its damage lands.</summary>
    public readonly struct HitPermission {

        public HitPermission(bool allowed, HitRefusal reason, float damageScale, Relation relation) {
            Allowed = allowed;
            Reason = reason;
            DamageScale = damageScale;
            Relation = relation;
        }

        public bool Allowed { get; }

        public HitRefusal Reason { get; }

        /// <summary>The share of the hit's damage that lands: 1 normally, less for reduced friendly fire.</summary>
        public float DamageScale { get; }

        /// <summary>How the attacker stands toward the receiver.</summary>
        public Relation Relation { get; }

        public static HitPermission Allow(Relation relation, float scale = 1f) { return new HitPermission(true, HitRefusal.None, scale, relation); }

        public static HitPermission Refuse(Relation relation, HitRefusal reason) { return new HitPermission(false, reason, 0f, relation); }
    }
}
