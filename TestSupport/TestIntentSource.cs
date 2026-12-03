using BBUnity.Input;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.TestSupport {

    /// <summary>
    /// An <see cref="IntentSource"/> a test drives by hand, so a state or a movement controller is tested with no device: press, release, set the move,
    /// then <see cref="Step"/> to run one fixed tick's latch. <c>new GameObject().AddComponent&lt;TestIntentSource&gt;()</c> makes one.
    /// </summary>
    public sealed class TestIntentSource : IntentSource {

        public const float DefaultStep = 0.02f;

        public TestIntentSource Press(TagDefinition tag) { Current.Press(tag); return this; }

        public TestIntentSource Release(TagDefinition tag) { Current.Release(tag); return this; }

        public TestIntentSource MoveTo(float x, float y = 0f) { Current.SetMove(new Vector2(x, y)); return this; }

        public TestIntentSource AimAt(Vector2 aim) { Current.SetAim(aim); return this; }

        /// <summary>Runs one fixed tick's latch (the tick the real service would run), counting buffers down by <paramref name="seconds"/>.</summary>
        public TestIntentSource Step(float seconds = DefaultStep) { LatchNow(seconds); return this; }

        /// <summary>Runs <paramref name="count"/> ticks.</summary>
        public TestIntentSource Step(int count, float seconds = DefaultStep) {
            for (var i = 0; i < count; i++) LatchNow(seconds);
            return this;
        }
    }
}
