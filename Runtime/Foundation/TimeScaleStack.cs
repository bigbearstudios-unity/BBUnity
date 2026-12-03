using System;
using System.Collections.Generic;
using BBUnity.Identity;

namespace BBUnity {
    /// <summary>Identifies one pushed scale, so it can be removed. The default value matches nothing.</summary>
    public readonly struct TimeScaleHandle : IEquatable<TimeScaleHandle> {

        internal TimeScaleHandle(int id) {
            Id = id;
        }

        internal int Id { get; }

        public bool IsValid => Id != 0;

        public bool Equals(TimeScaleHandle other) { return Id == other.Id; }
        public override bool Equals(object obj) { return obj is TimeScaleHandle other && Equals(other); }
        public override int GetHashCode() { return Id; }
    }

    /// <summary>
    /// The scale stack of one entity (Architecture Decisions §5). Each entry has an owner, a scale of zero or more and
    /// an optional duration on the game clock; <see cref="TimeScale"/> is the product of the entries. An entry goes
    /// when it is removed by handle or owner, when its duration ends (checked on read, so nobody has to tick the
    /// stack), or when the stack is bound to a lifetime that ends. Push and pop allocate nothing once the list has
    /// grown to its working size; the overloads that take a <see cref="Lifetime"/> allocate a callback.
    /// </summary>
    public sealed class TimeScaleStack : ITimeScaled {

        private struct Entry {
            public int Id;
            public UniqueId Owner;
            public float Scale;
            public double ExpiresAt; // game time; double.PositiveInfinity for none
        }

        private readonly GameClock _clock;
        private readonly List<Entry> _entries = new List<Entry>(4);
        private float _product = 1f;
        private double _nextExpiry = double.PositiveInfinity;
        private int _nextId;

        public TimeScaleStack(GameClock clock) {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>The product of the live entries, or 1 with none.</summary>
        public float TimeScale {
            get {
                if (_clock.GameTime >= _nextExpiry) RemoveExpired();
                return _product;
            }
        }

        public int Count {
            get {
                if (_clock.GameTime >= _nextExpiry) RemoveExpired();
                return _entries.Count;
            }
        }

        /// <summary>Pushes a scale that lasts until it is removed.</summary>
        public TimeScaleHandle Push(UniqueId owner, float scale) {
            return Add(owner, scale, double.PositiveInfinity);
        }

        /// <summary>Pushes a scale that ends after <paramref name="duration"/> seconds of game time.</summary>
        public TimeScaleHandle Push(UniqueId owner, float scale, float duration) {
            if (duration < 0f) throw new ArgumentOutOfRangeException(nameof(duration));
            return Add(owner, scale, _clock.GameTime + duration);
        }

        /// <summary>Pushes a scale that is also removed when <paramref name="ownerLifetime"/> ends. Allocates a callback.</summary>
        public TimeScaleHandle Push(UniqueId owner, float scale, Lifetime ownerLifetime) {
            if (ownerLifetime == null) throw new ArgumentNullException(nameof(ownerLifetime));
            var handle = Add(owner, scale, double.PositiveInfinity);
            ownerLifetime.OnEnd(() => Remove(handle));
            return handle;
        }

        /// <summary>Removes one entry. Returns false if it is already gone.</summary>
        public bool Remove(TimeScaleHandle handle) {
            if (!handle.IsValid) return false;
            for (var i = 0; i < _entries.Count; i++) {
                if (_entries[i].Id != handle.Id) continue;
                _entries.RemoveAt(i);
                Recalculate();
                return true;
            }
            return false;
        }

        /// <summary>Removes every entry pushed by the owner. Returns how many went.</summary>
        public int RemoveOwner(UniqueId owner) {
            var removed = 0;
            for (var i = _entries.Count - 1; i >= 0; i--) {
                if (!_entries[i].Owner.Equals(owner)) continue;
                _entries.RemoveAt(i);
                removed++;
            }
            if (removed > 0) Recalculate();
            return removed;
        }

        public void Clear() {
            _entries.Clear();
            Recalculate();
        }

        /// <summary>Empties the stack when the entity's lifetime ends.</summary>
        public void BindTo(Lifetime entityLifetime) {
            if (entityLifetime == null) throw new ArgumentNullException(nameof(entityLifetime));
            entityLifetime.OnEnd(Clear);
        }

        private TimeScaleHandle Add(UniqueId owner, float scale, double expiresAt) {
            if (scale < 0f || float.IsNaN(scale)) throw new ArgumentOutOfRangeException(nameof(scale), "A scale is zero or more.");
            _nextId++;
            _entries.Add(new Entry { Id = _nextId, Owner = owner, Scale = scale, ExpiresAt = expiresAt });
            Recalculate();
            return new TimeScaleHandle(_nextId);
        }

        private void RemoveExpired() {
            var now = _clock.GameTime;
            for (var i = _entries.Count - 1; i >= 0; i--) {
                if (_entries[i].ExpiresAt <= now) _entries.RemoveAt(i);
            }
            Recalculate();
        }

        // Recomputed from the entries instead of divided out, so a zero entry can be removed again.
        private void Recalculate() {
            var product = 1f;
            var next = double.PositiveInfinity;
            for (var i = 0; i < _entries.Count; i++) {
                product *= _entries[i].Scale;
                if (_entries[i].ExpiresAt < next) next = _entries[i].ExpiresAt;
            }
            _product = product;
            _nextExpiry = next;
        }
    }
}
