namespace BBUnity {
    /// <summary>A clock source that is set by hand, so a test or a replay controls time exactly.</summary>
    public sealed class ManualClockSource : IClockSource {

        public ManualClockSource(float frameDelta = 1f / 60f, float fixedDelta = 0.02f) {
            FrameDelta = frameDelta;
            FixedDelta = fixedDelta;
        }

        public float FrameDelta { get; set; }

        public float FixedDelta { get; set; }
    }
}
