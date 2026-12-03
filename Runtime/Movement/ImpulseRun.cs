using UnityEngine;

namespace BBUnity.Movement {

    /// <summary>
    /// An <see cref="Impulse"/> in progress: each step gives the part of its displacement covered in that step, so the total is exactly the
    /// displacement however the curve is shaped. A new impulse replaces the one running. Plain logic.
    /// </summary>
    public sealed class ImpulseRun {

        private Impulse _impulse;
        private float _remaining;

        public bool IsActive => _remaining > 0f;

        public void Start(in Impulse impulse) {
            if (impulse.Duration <= 0f) return;
            _impulse = impulse;
            _remaining = impulse.Duration;
        }

        public Vector2 Step(float delta) {
            if (_remaining <= 0f || delta <= 0f) return Vector2.zero;
            var step = Mathf.Min(delta, _remaining);
            var elapsed = _impulse.Duration - _remaining;
            var before = _impulse.Progress(elapsed / _impulse.Duration);
            var after = _impulse.Progress((elapsed + step) / _impulse.Duration);
            _remaining -= step;
            // A float remainder too small to move anything ends the run.
            if (_remaining < 0.00001f) _remaining = 0f;
            return _impulse.Displacement * (after - before);
        }

        public void Cancel() {
            _remaining = 0f;
        }
    }
}
