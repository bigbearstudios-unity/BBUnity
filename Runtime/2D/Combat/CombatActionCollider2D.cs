using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>
    /// 2D implementation of CombatActionCollider — requires a Collider2D (trigger) and forwards
    /// OnTriggerEnter2D into the base's dimension-agnostic hit processing.
    /// </summary>
    [AddComponentMenu("BBUnity/Combat/Combat Action Collider 2D")]
    [RequireComponent(typeof(Collider2D))]
    public class CombatActionCollider2D : CombatActionCollider {

        private void OnTriggerEnter2D(Collider2D col) {
            ProcessHit(col.gameObject, (Vector3)col.ClosestPoint(transform.position));
        }
    }
}
