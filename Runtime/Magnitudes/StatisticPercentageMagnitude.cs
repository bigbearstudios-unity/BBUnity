using UnityEngine;
using BBUnity.Statistics;

namespace BBUnity.Magnitudes {

    /// <summary>
    /// A percentage of the attacker's current value of a chosen statistic — e.g. Strength 100 at
    /// 50% deals 50 damage.
    /// </summary>
    [BBUnityMovedFrom(null, null, "StatisticPercentageDamageValue")]
    [System.Serializable, System.ComponentModel.DisplayName("Statistic Percentage")]
    public class StatisticPercentageMagnitude : Magnitude {

        [SerializeField, Tooltip("The statistic to take a percentage of. A resource gives its current amount, a value statistic its final value.")]
        private StatisticDefinition _definition;

        [SerializeField, Range(0f, 1f)]
        private float _percentage = 1f;

        public StatisticDefinition Definition => _definition;

        public override int Resolve(StatisticController attacker) {
            return Mathf.RoundToInt(Amount(attacker));
        }

        public override float ResolveFloat(in MagnitudeContext context) {
            return Amount(context.Attacker);
        }

        private float Amount(StatisticController attacker) {
            return attacker != null && _definition != null ? attacker.ValueOf(_definition) * _percentage : 0f;
        }
    }
}
