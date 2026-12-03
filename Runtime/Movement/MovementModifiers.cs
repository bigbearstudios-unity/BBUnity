using System;
using System.Collections.Generic;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Movement {

    /// <summary>One owned change to movement: multipliers (1 changes nothing), an added velocity (wind, a conveyor) and locked permissions.</summary>
    public sealed class MovementModifier {
        public float Speed = 1f;
        public float Acceleration = 1f;
        public float Gravity = 1f;
        public Vector2 ExtraVelocity;
        public MovementPermissions Locks = MovementPermissions.None;
    }

    /// <summary>
    /// The modifiers on one body. Each has an owner, so whatever added it can take it back; one with a duration also expires. Multipliers
    /// multiply together, extra velocities add and locks combine. Plain logic.
    /// </summary>
    public sealed class MovementModifiers {

        private struct Entry {
            public UniqueId Owner;
            public MovementModifier Modifier;
            public float Remaining;
        }

        private readonly List<Entry> _entries = new List<Entry>();

        public int Count => _entries.Count;

        /// <summary>Adds a modifier for an owner. A duration of 0 lasts until the owner removes it.</summary>
        public void Add(UniqueId owner, MovementModifier modifier, float duration = 0f) {
            if (modifier == null) throw new ArgumentNullException(nameof(modifier));
            _entries.Add(new Entry { Owner = owner, Modifier = modifier, Remaining = duration > 0f ? duration : float.PositiveInfinity });
        }

        /// <summary>Removes every modifier the owner added.</summary>
        public void Remove(UniqueId owner) {
            for (var i = _entries.Count - 1; i >= 0; i--) {
                if (_entries[i].Owner.Equals(owner)) _entries.RemoveAt(i);
            }
        }

        public void Clear() {
            _entries.Clear();
        }

        /// <summary>Counts durations down and drops what has run out.</summary>
        public void Step(float delta) {
            for (var i = _entries.Count - 1; i >= 0; i--) {
                var entry = _entries[i];
                entry.Remaining -= delta;
                if (entry.Remaining <= 0f) _entries.RemoveAt(i);
                else _entries[i] = entry;
            }
        }

        public Vector2 ExtraVelocity {
            get {
                var total = Vector2.zero;
                for (var i = 0; i < _entries.Count; i++) total += _entries[i].Modifier.ExtraVelocity;
                return total;
            }
        }

        public MovementPermissions Locks {
            get {
                var locks = MovementPermissions.None;
                for (var i = 0; i < _entries.Count; i++) locks |= _entries[i].Modifier.Locks;
                return locks;
            }
        }

        /// <summary>The numbers with every multiplier applied.</summary>
        public MovementNumbers Apply(MovementNumbers numbers) {
            for (var i = 0; i < _entries.Count; i++) {
                var modifier = _entries[i].Modifier;
                numbers.TopSpeed *= modifier.Speed;
                numbers.Acceleration *= modifier.Acceleration;
                numbers.Gravity *= modifier.Gravity;
            }
            return numbers;
        }
    }
}
