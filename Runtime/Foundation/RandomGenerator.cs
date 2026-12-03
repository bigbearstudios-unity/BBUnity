using System;

namespace BBUnity {
    /// <summary>
    /// A small seeded generator (SplitMix64). Its whole state is one 64-bit number, so it is cheap to copy, to save and
    /// to restore, and it allocates nothing. The algorithm is part of the replay and saved-state contract: the golden
    /// sequences in the tests must never be edited to match a change.
    /// <para>It is a mutable struct: keep it in a field or a local, and pass it by <c>ref</c>, never by value.</para>
    /// </summary>
    public struct RandomGenerator {

        private ulong _state;

        public RandomGenerator(ulong seed) {
            _state = seed;
        }

        /// <summary>The state to save. <c>new RandomGenerator(state)</c> continues the same sequence.</summary>
        public ulong State => _state;

        public ulong NextULong() {
            _state += 0x9E3779B97F4A7C15UL;
            return Mix(_state);
        }

        /// <summary>A float in [0, 1), with 24 bits of resolution.</summary>
        public float NextFloat() {
            return (NextULong() >> 40) * (1f / (1 << 24));
        }

        /// <summary>An integer in [0, <paramref name="maxExclusive"/>), without modulo bias.</summary>
        public int NextInt(int maxExclusive) {
            if (maxExclusive <= 0) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            return (int)NextBelow((ulong)maxExclusive);
        }

        /// <summary>An integer in [<paramref name="min"/>, <paramref name="maxExclusive"/>).</summary>
        public int Range(int min, int maxExclusive) {
            if (maxExclusive <= min) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            return min + (int)NextBelow((ulong)((long)maxExclusive - min));
        }

        /// <summary>A float in [<paramref name="min"/>, <paramref name="max"/>).</summary>
        public float Range(float min, float max) {
            return min + (max - min) * NextFloat();
        }

        /// <summary>True with the given probability (0 never, 1 always).</summary>
        public bool Chance(float probability) {
            return NextFloat() < probability;
        }

        public bool NextBool() {
            return (NextULong() & 1UL) != 0UL;
        }

        /// <summary>The SplitMix64 finalizer: spreads every input bit over the output.</summary>
        public static ulong Mix(ulong z) {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        private ulong NextBelow(ulong bound) {
            // Rejection sampling: drop the few values that would favor small results.
            var limit = ulong.MaxValue - (ulong.MaxValue % bound);
            ulong value;
            do {
                value = NextULong();
            } while (value >= limit);
            return value % bound;
        }
    }
}
