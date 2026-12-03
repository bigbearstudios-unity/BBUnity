using BBUnity.Events;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>A projectile was fired. Published on the game bus.</summary>
    public readonly struct ProjectileSpawned : IGameEvent {

        public ProjectileSpawned(UniqueId attacker, UniqueId action, Vector3 position) {
            Attacker = attacker;
            Action = action;
            Position = position;
        }

        /// <summary>The firing entity, or blank when it had none.</summary>
        public UniqueId Attacker { get; }

        public UniqueId Action { get; }

        public Vector3 Position { get; }
    }

    /// <summary>A projectile landed a hit on a receiver (a refused hit is not published).</summary>
    public readonly struct ProjectileHit : IGameEvent {

        public ProjectileHit(UniqueId attacker, UniqueId target, Vector3 point) {
            Attacker = attacker;
            Target = target;
            Point = point;
        }

        public UniqueId Attacker { get; }

        public UniqueId Target { get; }

        public Vector3 Point { get; }
    }

    /// <summary>A projectile's flight ended and it went back to its pool.</summary>
    public readonly struct ProjectileExpired : IGameEvent {

        public ProjectileExpired(UniqueId attacker, ProjectileEnd reason, Vector3 position) {
            Attacker = attacker;
            Reason = reason;
            Position = position;
        }

        public UniqueId Attacker { get; }

        public ProjectileEnd Reason { get; }

        public Vector3 Position { get; }
    }
}
