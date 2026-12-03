using System;
using BBUnity.Entities;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>Who a direct delivery hits.</summary>
    public enum DirectTarget {
        /// <summary>The entity using the action (a heal, a self buff).</summary>
        Self,
        /// <summary>The target the action was performed on (<see cref="CombatActionController.PerformOn"/>).</summary>
        Selected
    }

    /// <summary>
    /// No space: the target is handed straight to the damage pipeline (a turn-based attack, a scripted hit, a heal on oneself). The team rules
    /// still apply. Without a scene object the hit reaches the target's model directly; with one, through its damage controller so the hit effects
    /// and reactions play.
    /// </summary>
    [Serializable]
    public sealed class DirectDelivery : ActionDelivery {

        private static readonly BBUnity.Diagnostics.LogChannel Channel = new BBUnity.Diagnostics.LogChannel("Combat");

        [SerializeField] private DirectTarget _target = DirectTarget.Selected;

        public DirectDelivery() { }

        public DirectDelivery(DirectTarget target) { _target = target; }

        public DirectTarget Target => _target;

        protected override void Begin(in DeliveryContext context) {
            var attacker = context.Controller.Model;
            var target = _target == DirectTarget.Self ? attacker : context.Target;
            if (target == null) {
                Game.Log.Warning(Channel, "The direct action '{0}' had no target to hit.", context.Action.name);
                return;
            }
            HitLanding.TryLandOn(attacker, target, context.Controller.CreateHit(context.Action));
        }
    }
}
