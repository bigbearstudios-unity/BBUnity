using System;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>How a statistic's final value rounds, when that differs from the default (nearest whole number for whole-number statistics, no rounding for fractions).</summary>
    [BBUnityMovedFrom(null, null, "Rounding")]
    [Serializable]
    public sealed class Rounded : StatisticTrait {

        [SerializeField] private RoundingMode _mode = RoundingMode.Nearest;

        [SerializeField, Range(0, 6), Tooltip("Decimal places kept. 0 rounds to a whole number.")]
        private int _decimals;

        public Rounded() { }

        public Rounded(RoundingMode mode, int decimals = 0) {
            _mode = mode;
            _decimals = decimals;
        }

        public RoundingMode Mode => _mode;

        public int Decimals => _decimals;

        public float Round(float value) {
            return Apply(value, _mode, _decimals);
        }

        public static float Apply(float value, RoundingMode mode, int decimals) {
            var scale = 1f;
            for (var i = 0; i < decimals; i++) scale *= 10f;
            var scaled = (double)value * scale;
            double rounded;
            switch (mode) {
                case RoundingMode.Floor: rounded = Math.Floor(scaled); break;
                case RoundingMode.Ceiling: rounded = Math.Ceiling(scaled); break;
                case RoundingMode.TowardZero: rounded = Math.Truncate(scaled); break;
                default: rounded = Math.Round(scaled, MidpointRounding.AwayFromZero); break;
            }
            return (float)(rounded / scale);
        }
    }
}
