using UnityEngine;
using BBUnity.Statistics;

namespace BBUnity.Magnitudes {

    [BBUnityMovedFrom(null, null, "StaticMagnitude")]
    [BBUnityMovedFrom(null, null, "StaticDamageValue")]
    [BBUnityMovedFrom("BBUnity.Gameplay.Entities.Controllers.Combat.DamageValues", "Unity.BBUnity", "StaticDamageValue")]
    [System.Serializable, System.ComponentModel.DisplayName("Fixed")]
    public class FixedMagnitude : Magnitude {

        [SerializeField]
        private float _amount;

        public override int Resolve(StatisticController attacker) {
            return Mathf.RoundToInt(_amount);
        }

        public override float ResolveFloat(in MagnitudeContext context) {
            return _amount;
        }
    }
}
