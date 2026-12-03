using UnityEngine;
using BBUnity.Magnitudes;
using BBUnity.Statistics;

namespace BBUnity.Combat {

    /// <summary>
    /// One "damage this statistic, using this damage type" entry on an Attack — pick the target
    /// statistic, then a Magnitude (Static / Range / Statistic /
    /// Statistic Percentage), then whatever values that type needs. An Attack can carry any
    /// number of these, so a single attack can damage Health, Poise, or any future statistic, all
    /// from the same list rather than a fixed field per known statistic.
    /// </summary>
    [System.Serializable]
    public class DamageEntry {

        [SerializeField, Tooltip("The resource this entry damages (Health, Poise).")]
        private ResourceStatisticDefinition _target;

        [SerializeReference]
        private Magnitude _damageValue;

        public ResourceStatisticDefinition Target => _target;

        /// <summary>The damage resolved for the attacker described by <paramref name="context"/>; 0 with no value set.</summary>
        public float ResolveAmount(in MagnitudeContext context) {
            return _damageValue != null ? _damageValue.ResolveFloat(context) : 0f;
        }

        public float ResolveAmount(StatisticController attacker) {
            return _damageValue != null ? _damageValue.ResolveFloat(new MagnitudeContext(attacker, attacker != null ? attacker.Model : null)) : 0f;
        }
    }
}
