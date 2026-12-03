using System;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// The shape of a projectile's path on top of its speed, gravity and drag: a sideways offset from the straight line over its age. A new
    /// shape is a new class. Deterministic: it depends only on the age.
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class ProjectileMotion {

        /// <summary>How far to the left of the heading the projectile is at this age, in units. Zero is a straight line.</summary>
        public abstract float Lateral(float age);
    }

    /// <summary>A straight line (with the definition's gravity and drag: an arc when gravity is set).</summary>
    [Serializable]
    public sealed class StraightMotion : ProjectileMotion {
        public override float Lateral(float age) { return 0f; }
    }

    /// <summary>A wave around the straight line: a wobbling bolt.</summary>
    [Serializable]
    public sealed class SineMotion : ProjectileMotion {

        [SerializeField, Min(0f), Tooltip("How far it swings to each side, in units.")] private float _amplitude = 0.5f;
        [SerializeField, Min(0f), Tooltip("Swings per second.")] private float _frequency = 2f;

        public SineMotion() { }

        public SineMotion(float amplitude, float frequency) {
            _amplitude = amplitude;
            _frequency = frequency;
        }

        public override float Lateral(float age) {
            return _amplitude * Mathf.Sin(2f * Mathf.PI * _frequency * age);
        }
    }
}
