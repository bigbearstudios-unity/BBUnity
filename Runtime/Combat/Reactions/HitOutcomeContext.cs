using BBUnity.Conditions;
using UnityEngine;

namespace BBUnity.Combat.Reactions {

    /// <summary>
    /// What an on-hit outcome acts on: everything in <see cref="OutcomeContext"/> (<see cref="ConditionContext.Self"/> is the attacker's
    /// model and <see cref="ConditionContext.Target"/> the receiver's), plus the hit, the receiver's controller, where the hit came from
    /// and what the damage did.
    /// </summary>
    public class HitOutcomeContext : OutcomeContext {

        public HitInfo Hit { get; set; }

        public DamageController Receiver { get; set; }

        /// <summary>The attacker's transform, or null when the hit has no known origin.</summary>
        public Transform Attacker { get; set; }

        public DamageResult Result { get; set; }
    }
}
