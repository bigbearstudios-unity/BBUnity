using BBUnity.Events;
using BBUnity.Identity;

namespace BBUnity.Combat {

    /// <summary>An entity lost resources to a hit. Published on the game bus after the hit is applied.</summary>
    public readonly struct EntityDamaged : IGameEvent {

        public EntityDamaged(UniqueId entity, UniqueId attacker, float total, bool isCritical) {
            Entity = entity;
            Attacker = attacker;
            Total = total;
            IsCritical = isCritical;
        }

        public UniqueId Entity { get; }

        /// <summary>The attacking entity, or blank when the hit had none.</summary>
        public UniqueId Attacker { get; }

        /// <summary>Everything taken across every resource, shields included.</summary>
        public float Total { get; }

        public bool IsCritical { get; }
    }

    /// <summary>An interceptor took a hit (a block, a parry, a reflect), so it did no damage. Published on the game bus.</summary>
    public readonly struct HitBlocked : IGameEvent {

        public HitBlocked(UniqueId entity, UniqueId attacker) {
            Entity = entity;
            Attacker = attacker;
        }

        public UniqueId Entity { get; }

        public UniqueId Attacker { get; }
    }

    /// <summary>An entity was pushed by a hit (<c>KnockbackOutcome</c> or its hit reaction row). Published on the game bus when the push starts.</summary>
    public readonly struct KnockbackApplied : IGameEvent {

        public KnockbackApplied(UniqueId target, UniqueId source, UnityEngine.Vector2 displacement) {
            Target = target;
            Source = source;
            Displacement = displacement;
        }

        public UniqueId Target { get; }

        /// <summary>The attacking entity, or blank when the push had none.</summary>
        public UniqueId Source { get; }

        /// <summary>The total distance and direction of the push.</summary>
        public UnityEngine.Vector2 Displacement { get; }
    }
}
