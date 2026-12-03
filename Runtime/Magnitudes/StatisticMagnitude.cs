using UnityEngine;
using BBUnity.Statistics;

namespace BBUnity.Magnitudes {

    /// <summary>
    /// The attacker's raw current value of a chosen statistic — e.g. "Strength" dealing damage
    /// equal to its current value.
    /// </summary>
    [BBUnityMovedFrom(null, null, "StatisticDamageValue")]
    [System.Serializable, System.ComponentModel.DisplayName("Statistic")]
    public class StatisticMagnitude : Magnitude {

        [SerializeField, Tooltip("The statistic to read. A resource gives its current amount, a value statistic its final value.")]
        private StatisticDefinition _definition;

        public StatisticDefinition Definition => _definition;

        public override int Resolve(StatisticController attacker) {
            return Mathf.RoundToInt(ResolveFloat(attacker));
        }

        public override float ResolveFloat(in MagnitudeContext context) {
            return ResolveFloat(context.Attacker);
        }

        private float ResolveFloat(StatisticController attacker) {
            return attacker != null && _definition != null ? attacker.ValueOf(_definition) : 0f;
        }
    }
}
