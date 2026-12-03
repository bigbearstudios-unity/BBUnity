namespace BBUnity {
    /// <summary>
    /// A named, stateful stream of random numbers for moment-to-moment gameplay (Combat, AI), so a roll in one
    /// system never disturbs another. Get one from <see cref="RandomService.Stream"/>. Not thread safe.
    /// </summary>
    public sealed class RandomStream {

        private RandomGenerator _generator;

        internal RandomStream(string name, ulong seed) {
            Name = name;
            _generator = new RandomGenerator(seed);
        }

        public string Name { get; }

        /// <summary>The state to save and restore (see <see cref="RandomService.SaveStreams"/>).</summary>
        public ulong State {
            get => _generator.State;
            internal set => _generator = new RandomGenerator(value);
        }

        public ulong NextULong() { return _generator.NextULong(); }
        public float NextFloat() { return _generator.NextFloat(); }
        public int NextInt(int maxExclusive) { return _generator.NextInt(maxExclusive); }
        public int Range(int min, int maxExclusive) { return _generator.Range(min, maxExclusive); }
        public float Range(float min, float max) { return _generator.Range(min, max); }
        public bool Chance(float probability) { return _generator.Chance(probability); }
        public bool NextBool() { return _generator.NextBool(); }
    }
}
