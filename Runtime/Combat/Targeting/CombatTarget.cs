using BBUnity.Entities;
using BBUnity.Events;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Combat.Targeting {

    /// <summary>
    /// What an entity's actions are aimed at: an entity (held as an <see cref="EntityRef"/>, never the model itself), or a world point, and the
    /// aim direction. It is all a delivery needs from targeting.
    /// </summary>
    public readonly struct CombatTarget {

        public CombatTarget(EntityRef entity, Vector2 point, Vector2 aim, bool hasPoint) {
            Entity = entity;
            Point = point;
            Aim = aim;
            HasPoint = hasPoint;
        }

        public EntityRef Entity { get; }

        /// <summary>Where the target is (or where the aim lands, for a point target).</summary>
        public Vector2 Point { get; }

        /// <summary>The direction to fire in (a unit vector).</summary>
        public Vector2 Aim { get; }

        public bool HasPoint { get; }

        public bool HasEntity => !Entity.IsNull;

        public bool HasTarget => HasEntity || HasPoint;

        /// <summary>Only an aim direction, no target.</summary>
        public static CombatTarget AimedAt(Vector2 aim) { return new CombatTarget(default, default, aim, false); }

        public static CombatTarget OnEntity(EntityModel model, Vector2 point, Vector2 aim) { return new CombatTarget(new EntityRef(model), point, aim, true); }

        public static CombatTarget AtPoint(Vector2 point, Vector2 aim) { return new CombatTarget(default, point, aim, true); }
    }

    /// <summary>Why a held target was let go.</summary>
    public enum TargetLostReason {
        /// <summary>It died (its entity ended).</summary>
        Died,
        /// <summary>The entity is no longer in the world (despawned, or it never had a body).</summary>
        Gone,
        /// <summary>It went beyond the break distance.</summary>
        OutOfRange,
        /// <summary>Something now stands between.</summary>
        LineOfSight,
        /// <summary>It no longer matches the filter (its relation or tags changed, or it cannot be seen).</summary>
        Filtered,
        /// <summary>The player let go (the release intent), or the targeting was switched off.</summary>
        Released
    }

    /// <summary>An entity picked up a target it had none of. Published on the game bus.</summary>
    public readonly struct TargetAcquired : IGameEvent {
        public TargetAcquired(UniqueId seeker, UniqueId target) { Seeker = seeker; Target = target; }
        public UniqueId Seeker { get; }
        public UniqueId Target { get; }
    }

    /// <summary>An entity moved from one target to another (a cycle, or something better came along).</summary>
    public readonly struct TargetChanged : IGameEvent {
        public TargetChanged(UniqueId seeker, UniqueId from, UniqueId to) { Seeker = seeker; From = from; To = to; }
        public UniqueId Seeker { get; }
        public UniqueId From { get; }
        public UniqueId To { get; }
    }

    /// <summary>An entity lost its target and has none.</summary>
    public readonly struct TargetLost : IGameEvent {
        public TargetLost(UniqueId seeker, UniqueId target, TargetLostReason reason) { Seeker = seeker; Target = target; Reason = reason; }
        public UniqueId Seeker { get; }
        public UniqueId Target { get; }
        public TargetLostReason Reason { get; }
    }
}
