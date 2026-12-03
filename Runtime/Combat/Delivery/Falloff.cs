using System;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// How much of the damage reaches something at a share of a delivery's reach: 1 at the muzzle or centre of a blast, less further out. A curve over
    /// 0 to 1 and a floor it never drops under. The default is no falloff.
    /// </summary>
    [Serializable]
    public sealed class Falloff {

        [SerializeField, Tooltip("The share of the damage (up) over the share of the reach (across, 0 at the start, 1 at the end).")]
        private AnimationCurve _curve = AnimationCurve.Constant(0f, 1f, 1f);

        [SerializeField, Range(0f, 1f), Tooltip("The least share of the damage it ever does.")]
        private float _minimum;

        public Falloff() { }

        public Falloff(AnimationCurve curve, float minimum = 0f) {
            _curve = curve;
            _minimum = minimum;
        }

        public static Falloff None => new Falloff();

        /// <summary>A straight line from full damage at the start to <paramref name="atEnd"/> at the end.</summary>
        public static Falloff Linear(float atEnd) {
            return new Falloff(AnimationCurve.Linear(0f, 1f, 1f, atEnd));
        }

        public float Minimum => _minimum;

        /// <summary>The damage multiplier at <paramref name="fraction"/> of the reach (clamped to 0 to 1).</summary>
        public float Evaluate(float fraction) {
            if (_curve == null || _curve.length == 0) return 1f;
            return Mathf.Max(_minimum, _curve.Evaluate(Mathf.Clamp01(fraction)));
        }
    }
}
