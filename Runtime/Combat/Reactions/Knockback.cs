using BBUnity.Entities;
using BBUnity.Movement;
using UnityEngine;

namespace BBUnity.Combat.Reactions {

    /// <summary>Pushes a game object through its <see cref="IImpulseReceiver"/>: the one place a knockback reaches the scene.</summary>
    public static class Knockback {

        /// <summary>
        /// Builds the impulse from the settings and hands it to the body. Returns false when there is nothing to push, no body that can be
        /// pushed, or the settings give no push (no distance, fully resisted).
        /// </summary>
        public static bool Apply(KnockbackSettings settings, in HitInfo hit, GameObject target, Transform source, EntityModel targetModel, float scale) {
            if (settings == null || target == null) return false;
            var body = target.GetComponent<IImpulseReceiver>();
            if (body == null) return false;

            Vector2? from = source != null ? (Vector2)source.position : (Vector2?)null;
            var facing = Mathf.Sign(target.transform.localScale.x);
            Impulse impulse;
            if (!settings.TryBuild(hit, target.transform.position, from, facing, targetModel != null ? targetModel.Statistics : null, scale, out impulse)) return false;

            body.AddImpulse(impulse);
            if (Game.HasSession && targetModel != null) {
                Game.Events.Publish(new KnockbackApplied(targetModel.Id, hit.Attacker.Id, impulse.Displacement));
            }
            return true;
        }
    }
}
