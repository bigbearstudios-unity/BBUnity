using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// The last step every delivery shares: a contact with a hurtbox becomes a hit if the team rules allow it, with the share of damage they
    /// allow (reduced friendly fire), and goes to the receiver's <see cref="DamageController"/>.
    /// With no model on either side there are no teams to ask, so the hit lands as it always did.
    /// </summary>
    public static class HitLanding {

        // The combat log and the debugger want to know why a hit did not land.
        private static void Refused(BBUnity.Entities.EntityModel attacker, BBUnity.Entities.EntityModel receiver, in HitInfo hit, in HitPermission permission) {
            Game.Events.Publish(new HitRefused(receiver.Id, attacker.Id, hit.Action != null ? hit.Action.Id : default, permission.Reason, permission.Relation));
        }

        /// <summary>Lands <paramref name="hit"/> on the receiver. Returns false when the rules refuse it.</summary>
        public static bool TryLand(BBUnity.Entities.EntityModel attacker, CombatActionReceiver receiver, HitInfo hit, Vector3? contactPoint = null) {
            if (contactPoint.HasValue) hit = hit.WithPoint(contactPoint.Value);

            var scale = 1f;
            var receiverModel = receiver.Model;
            if (attacker != null && receiverModel != null && Game.HasSession) {
                var permission = CombatRelations.For(Game.Session).CanHit(attacker, receiverModel, hit.Action);
                if (!permission.Allowed) { Refused(attacker, receiverModel, hit, permission); return false; }
                scale = permission.DamageScale;
            }

            receiver.ReceiveHit(hit.WithDamageScale(scale));
            return true;
        }

        /// <summary>
        /// Lands <paramref name="hit"/> on a model with no hurtbox in between (a direct delivery). The team rules apply; a model with a scene
        /// <see cref="DamageController"/> takes it through that, so the hit effects and reactions play.
        /// </summary>
        public static bool TryLandOn(BBUnity.Entities.EntityModel attacker, BBUnity.Entities.EntityModel target, HitInfo hit, Vector3? point = null) {
            if (point.HasValue) hit = hit.WithPoint(point.Value);

            var scale = 1f;
            if (attacker != null && Game.HasSession) {
                var permission = CombatRelations.For(Game.Session).CanHit(attacker, target, hit.Action);
                if (!permission.Allowed) { Refused(attacker, target, hit, permission); return false; }
                scale = permission.DamageScale;
            }
            hit = hit.WithDamageScale(scale);

            var controller = target.View != null ? target.View.GetComponentInChildren<DamageController>() : null;
            if (controller != null) {
                controller.Receive(hit);
            } else {
                target.Damage.Receive(hit);
            }
            return true;
        }
    }
}
