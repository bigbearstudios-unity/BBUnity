using UnityEngine;
using BBUnity.Statistics;

namespace BBUnity.Magnitudes {

    /// <summary>
    /// A fixed amount for each stack of a status effect (+2 per stack). With no effect in the context the stack count is 1, so
    /// it gives one stack's worth. The user of a stack-based magnitude resolves it again when the stack count changes.
    /// </summary>
    [BBUnityMovedFrom(null, null, "PerStack")]
    [System.Serializable, System.ComponentModel.DisplayName("Per Stack")]
    public class PerStackMagnitude : Magnitude {

        [SerializeField]
        private float _amountPerStack = 1f;

        public PerStackMagnitude() { }

        public PerStackMagnitude(float amountPerStack) {
            _amountPerStack = amountPerStack;
        }

        public override int Resolve(StatisticController attacker) {
            return Mathf.RoundToInt(_amountPerStack);
        }

        public override int Resolve(in MagnitudeContext context) {
            return Mathf.RoundToInt(ResolveFloat(context));
        }

        public override float ResolveFloat(in MagnitudeContext context) {
            return _amountPerStack * Mathf.Max(0, context.Stacks);
        }
    }
}
