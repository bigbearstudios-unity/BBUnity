using UnityEngine;

namespace BBUnity.Movement {

    /// <summary>
    /// Pushes a body that has a Rigidbody2D and no movement controller of its own (an enemy that chases by moving its rigidbody): an
    /// <see cref="Impulse"/> moves it by its displacement in total over its duration, following the impulse's curve. While one runs
    /// <see cref="IsForced"/> is true and the body's own movement stands aside. The platforming movement controller takes this job over
    /// when the movement work (Phase 6) gives it the same interface.
    /// <para>
    /// It moves by the change in the curve's progress each fixed step rather than setting a velocity, so the total distance is exactly the
    /// displacement however the curve is shaped. It does not look at walls: the rigidbody's own collision stops it.
    /// </para>
    /// </summary>
    [AddComponentMenu("BBUnity/Movement/Rigidbody 2D Impulse Receiver")]
    [RequireComponent(typeof(Rigidbody2D))]
    public class Rigidbody2DImpulseReceiver : MonoBehaviour, IImpulseReceiver {

        private Rigidbody2D _rigidbody;
        private Impulse _impulse;
        private float _remaining;

        public bool IsForced => _remaining > 0f;

        private void Awake() {
            _rigidbody = GetComponent<Rigidbody2D>();
        }

        public void AddImpulse(in Impulse impulse) {
            if (impulse.Duration <= 0f) return;
            _impulse = impulse;
            _remaining = impulse.Duration;
        }

        private void FixedUpdate() {
            if (_remaining <= 0f) return;
            Step(Time.fixedDeltaTime);
        }

        // Public so a test can drive it without a physics step.
        public void Step(float delta) {
            var step = Mathf.Min(delta, _remaining);
            var elapsedBefore = _impulse.Duration - _remaining;
            var before = _impulse.Progress(elapsedBefore / _impulse.Duration);
            var after = _impulse.Progress((elapsedBefore + step) / _impulse.Duration);

            if (_rigidbody == null) _rigidbody = GetComponent<Rigidbody2D>();
            _rigidbody.MovePosition(_rigidbody.position + _impulse.Displacement * (after - before));
            _remaining -= step;
        }
    }
}
