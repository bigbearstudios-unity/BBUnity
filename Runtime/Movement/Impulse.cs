using UnityEngine;

namespace BBUnity.Movement {

    /// <summary>How an <see cref="Impulse"/> treats the body's own resistance: a push can be resisted, a launch is a fixed arc that ignores it (a juggle).</summary>
    public enum ImpulseMode {
        Push,
        Launch
    }

    /// <summary>
    /// A push on a body: it is moved <see cref="Displacement"/> in total over <see cref="Duration"/> seconds, following <see cref="Curve"/>
    /// (the fraction of the distance covered, over normalised time; none gives a cubic ease-out, a fast burst that slows to a stop).
    /// Knockback, explosions and bounces all ask for one through <see cref="IImpulseReceiver"/>.
    /// </summary>
    public readonly struct Impulse {

        public readonly Vector2 Displacement;
        public readonly float Duration;
        public readonly AnimationCurve Curve;
        public readonly ImpulseMode Mode;

        public Impulse(Vector2 displacement, float duration, AnimationCurve curve = null, ImpulseMode mode = ImpulseMode.Push) {
            Displacement = displacement;
            Duration = duration;
            Curve = curve;
            Mode = mode;
        }

        /// <summary>The fraction of the distance covered after <paramref name="normalisedTime"/> (0 to 1) of the duration.</summary>
        public float Progress(float normalisedTime) {
            var t = Mathf.Clamp01(normalisedTime);
            if (Curve != null && Curve.length > 0) return Curve.Evaluate(t);
            var rest = 1f - t;
            return 1f - rest * rest * rest;
        }
    }

    /// <summary>
    /// A body that can be pushed: the single entry point for knockback (<c>Movement and Physics.md</c>). The movement controllers
    /// implement it; a 2D body with no controller of its own uses <c>Rigidbody2DImpulseReceiver</c>. An entity with none is not pushed.
    /// </summary>
    public interface IImpulseReceiver {

        /// <summary>True while an impulse is moving the body, so the body's own movement (a chase) must stand aside.</summary>
        bool IsForced { get; }

        /// <summary>Starts the impulse. A new one replaces the one in progress.</summary>
        void AddImpulse(in Impulse impulse);
    }
}
