using UnityEngine;

namespace BBUnity.Input {

    /// <summary>
    /// An <see cref="IntentSource"/> that plays back an <see cref="IntentRecording"/>, one frame per fixed tick, then goes quiet (no move, nothing held).
    /// The same entity run on the same seed then does the same thing, for a replay, demo mode or reproducing a bug.
    /// </summary>
    [AddComponentMenu("BBUnity/Input/Replay Intent Source")]
    public class ReplayIntentSource : IntentSource {

        private IntentRecording _recording;
        private int _next;

        public IntentRecording Recording => _recording;

        /// <summary>True from <see cref="Play"/> until the last frame has been written.</summary>
        public bool IsPlaying => _recording != null && _next < _recording.Count;

        /// <summary>The frame the next tick will play.</summary>
        public int Position => _next;

        /// <summary>Starts a recording from its first frame. Playing nothing (null) stops.</summary>
        public void Play(IntentRecording recording) {
            _recording = recording;
            _next = 0;
            Current.Clear();
        }

        protected override void Sample(Intent intent) {
            if (_recording == null) return;
            if (_next < _recording.Count) {
                _recording.Apply(_next, intent);
                _next++;
            } else {
                intent.Clear();
            }
        }
    }
}
