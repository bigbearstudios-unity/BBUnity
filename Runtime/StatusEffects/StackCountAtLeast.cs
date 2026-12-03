using System;
using BBUnity.Conditions;
using UnityEngine;

namespace BBUnity.StatusEffects {

    /// <summary>
    /// Passes when the status effect it is asked about has at least this many stacks. Use it in an effect's "ends when" or in a part's
    /// condition ("explode at 5 stacks"). The state passes the effect as the context's counterparty; with none it fails.
    /// </summary>
    [Serializable, System.ComponentModel.DisplayName("Stack Count At Least")]
    public sealed class StackCountAtLeast : Condition {

        [SerializeField, Min(1)] private int _count = 2;

        public StackCountAtLeast() { }

        public StackCountAtLeast(int count) { _count = count; }

        public int Count => _count;

        public override ConditionResult Evaluate(ConditionContext context) {
            var effect = context != null ? context.Counterparty as StatusEffectInstance : null;
            return effect != null && effect.Stacks >= _count ? ConditionResult.Pass : ConditionResult.Fail();
        }
    }
}
