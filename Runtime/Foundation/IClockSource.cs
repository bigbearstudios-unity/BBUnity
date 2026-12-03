namespace BBUnity {
    /// <summary>
    /// Where a <see cref="GameClock"/> gets its numbers. The Unity source reads the engine, whose frame delta already
    /// includes the global time scale; the manual source is driven by hand for tests and replays.
    /// </summary>
    public interface IClockSource {

        /// <summary>The length of the current frame in seconds, with the global time scale applied.</summary>
        float FrameDelta { get; }

        /// <summary>The length of one fixed tick in seconds.</summary>
        float FixedDelta { get; }
    }
}
