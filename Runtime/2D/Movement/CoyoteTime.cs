using UnityEngine;

namespace BBUnity.Movement {

    /// <summary>
    /// The grace period after walking off a ledge during which a jump is still honored. It counts the body's own time, so hit stop and a
    /// pause hold it. The serialized threshold is the controller's old setting, read until a movement profile replaces it.
    /// </summary>
    [System.Serializable]
    public class CoyoteTime {

        [SerializeField, Tooltip("The threshold for Coyote time. This is the amount of time, in milliseconds, in which coyote time is available.")]
        private int _thresholdTime = 100;

        private bool _running = false;
        private float _elapsed = 0f;

        public int ThresholdMilliseconds => _thresholdTime;

        /// <summary>Ends the window.</summary>
        public void Reset() {
            _running = false;
            _elapsed = 0f;
        }

        /// <summary>Opens the window.</summary>
        public void Start() {
            _running = true;
            _elapsed = 0f;
        }

        public void Advance(float delta) {
            if (_running) _elapsed += delta;
        }

        /// <summary>True while the window opened less than <paramref name="milliseconds"/> ago.</summary>
        public bool IsAvailable(int milliseconds) {
            // The small allowance stops a sum of fixed steps that should equal the threshold from counting as just under it.
            return _running && _elapsed * 1000f < milliseconds - 0.01f;
        }
    }
}
