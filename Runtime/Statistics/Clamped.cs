using System;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>A minimum and a maximum for a value statistic, either optional: the final value is clamped to them after modifiers.</summary>
    [Serializable]
    public sealed class Clamped : StatisticTrait {

        [SerializeField] private bool _hasMinimum;
        [SerializeField] private float _minimum;
        [SerializeField] private bool _hasMaximum;
        [SerializeField] private float _maximum = 100f;

        public Clamped() { }

        public Clamped(float? minimum, float? maximum) {
            _hasMinimum = minimum.HasValue;
            _minimum = minimum ?? 0f;
            _hasMaximum = maximum.HasValue;
            _maximum = maximum ?? 100f;
        }

        public float Minimum => _hasMinimum ? _minimum : float.NegativeInfinity;

        public float Maximum => _hasMaximum ? _maximum : float.PositiveInfinity;
    }
}
