using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace BBUnity {
    /// <summary>The saved state of one stream.</summary>
    [Serializable]
    public struct RandomStreamState {
        public string Name;
        public ulong State;
    }

    /// <summary>
    /// The one source of randomness for gameplay (Architecture Decisions §2), with three kinds:
    /// <list type="bullet">
    /// <item><b>Keyed</b> (<see cref="Roll"/>, <see cref="For"/>): a pure function of the world seed and a key, so the
    /// same key gives the same result in any order and after a reload. Build keys with <see cref="StableHash"/>.</item>
    /// <item><b>Streams</b> (<see cref="Stream"/>): named and stateful, seeded from the world seed and the session
    /// counter. Their state can be saved and restored for games that opt in.</item>
    /// <item><b>Cosmetic</b> (<see cref="Cosmetic"/>): unseeded, for presentation only, never saved and not part of replays.</item>
    /// </list>
    /// Gameplay code does not use <c>UnityEngine.Random</c> or <c>System.Random</c>. Not thread safe.
    /// </summary>
    public sealed class RandomService {

        private readonly Dictionary<string, RandomStream> _streams = new Dictionary<string, RandomStream>(StringComparer.Ordinal);

        /// <param name="worldSeed">The seed keyed rolls and streams derive from.</param>
        /// <param name="sessionCounter">Different for each session of the same world, so streams differ between sessions.</param>
        /// <param name="cosmeticSeed">Only for tests; by default the cosmetic stream is seeded from the clock.</param>
        public RandomService(ulong worldSeed, ulong sessionCounter = 0, ulong? cosmeticSeed = null) {
            WorldSeed = worldSeed;
            SessionCounter = sessionCounter;
            var seed = cosmeticSeed ?? RandomGenerator.Mix((ulong)Stopwatch.GetTimestamp() ^ (ulong)DateTime.UtcNow.Ticks);
            Cosmetic = new RandomStream("Cosmetic", seed);
        }

        public ulong WorldSeed { get; }

        public ulong SessionCounter { get; }

        /// <summary>Unseeded randomness for presentation. Never use it for anything that affects game state.</summary>
        public RandomStream Cosmetic { get; }

        /// <summary>A keyed roll: the same (world seed, key, index) always gives the same number, whatever else was rolled.</summary>
        public ulong Roll(ulong key, int index) {
            return RandomGenerator.Mix(StableHash.Combine(StableHash.Combine(WorldSeed, key), (ulong)(uint)index));
        }

        /// <summary>A keyed float in [0, 1).</summary>
        public float RollFloat(ulong key, int index) {
            return (Roll(key, index) >> 40) * (1f / (1 << 24));
        }

        /// <summary>A keyed integer in [0, <paramref name="maxExclusive"/>).</summary>
        public int RollInt(ulong key, int index, int maxExclusive) {
            var generator = new RandomGenerator(Roll(key, index));
            return generator.NextInt(maxExclusive);
        }

        /// <summary>
        /// A generator for a key, for a result that needs many numbers (a room, a chest's contents). Its sequence is
        /// fixed by the world seed and the key alone, so keep the generator local and draw in a fixed order.
        /// </summary>
        public RandomGenerator For(ulong key) {
            return new RandomGenerator(RandomGenerator.Mix(StableHash.Combine(StableHash.Combine(WorldSeed, key), StableHash.Empty)));
        }

        /// <summary>The named stream, created on first use from the world seed, the session counter and the name.</summary>
        public RandomStream Stream(string name) {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("A stream needs a name.", nameof(name));
            RandomStream stream;
            if (!_streams.TryGetValue(name, out stream)) {
                var seed = StableHash.Combine(StableHash.Combine(WorldSeed, SessionCounter), StableHash.Hash(name));
                stream = new RandomStream(name, RandomGenerator.Mix(seed));
                _streams.Add(name, stream);
            }
            return stream;
        }

        /// <summary>The state of every stream created so far, ordered by name. The cosmetic stream is never included.</summary>
        public RandomStreamState[] SaveStreams() {
            var result = new RandomStreamState[_streams.Count];
            var i = 0;
            foreach (var stream in _streams.Values) result[i++] = new RandomStreamState { Name = stream.Name, State = stream.State };
            Array.Sort(result, (a, b) => string.CompareOrdinal(a.Name, b.Name));
            return result;
        }

        /// <summary>Restores saved streams, creating any that do not exist yet. Streams not in the list keep their state.</summary>
        public void LoadStreams(RandomStreamState[] states) {
            if (states == null) return;
            for (var i = 0; i < states.Length; i++) Stream(states[i].Name).State = states[i].State;
        }
    }
}
