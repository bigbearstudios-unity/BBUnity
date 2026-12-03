namespace BBUnity {
    /// <summary>
    /// Game time and the fixed tick count. Gameplay reads time only through this class: <see cref="DeltaFor"/> on a
    /// frame and <see cref="FixedDeltaFor"/> on a fixed tick, never <c>Time.deltaTime</c>. The source's frame delta
    /// already includes the global scale (so a pause is a delta of zero); an entity's own scale multiplies it.
    /// Whoever drives the game loop calls <see cref="AdvanceFrame"/> once per frame, before gameplay reads it, and
    /// <see cref="AdvanceTick"/> once per fixed tick.
    /// </summary>
    public sealed class GameClock {

        private readonly IClockSource _source;

        public GameClock(IClockSource source) {
            _source = source ?? throw new System.ArgumentNullException(nameof(source));
        }

        /// <summary>Seconds of game time: the sum of every frame delta so far. It stands still while paused.</summary>
        public double GameTime { get; private set; }

        /// <summary>How many fixed ticks have run. This, not the frame count, is what replays and traces count.</summary>
        public long TickCount { get; private set; }

        public long FrameCount { get; private set; }

        /// <summary>The global frame delta.</summary>
        public float Delta => _source.FrameDelta;

        /// <summary>The global fixed delta.</summary>
        public float FixedDelta => _source.FixedDelta;

        public void AdvanceFrame() {
            FrameCount++;
            GameTime += _source.FrameDelta;
        }

        public void AdvanceTick() {
            TickCount++;
        }

        /// <summary>The frame delta for the entity: the global delta times its scale. A null entity runs at the global pace.</summary>
        public float DeltaFor(ITimeScaled entity) {
            return entity == null ? _source.FrameDelta : _source.FrameDelta * entity.TimeScale;
        }

        /// <summary>The fixed-tick delta for the entity: the global fixed delta times its scale.</summary>
        public float FixedDeltaFor(ITimeScaled entity) {
            return entity == null ? _source.FixedDelta : _source.FixedDelta * entity.TimeScale;
        }
    }
}
