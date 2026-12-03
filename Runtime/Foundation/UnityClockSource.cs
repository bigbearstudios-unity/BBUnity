using UnityEngine;

namespace BBUnity {
    /// <summary>
    /// Reads Unity's time. This is the one place in gameplay-facing code that touches <c>Time.deltaTime</c> and
    /// <c>Time.fixedDeltaTime</c>; everything else asks the <see cref="GameClock"/>.
    /// </summary>
    public sealed class UnityClockSource : IClockSource {

        public float FrameDelta => Time.deltaTime;

        public float FixedDelta => Time.fixedDeltaTime;
    }
}
