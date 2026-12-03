using System.Collections.Generic;

using UnityEngine;

using BBUnity.Combat.Delivery;
using BBUnity.Pools;

namespace BBUnity.Combat {

    /// <summary>
    /// Lives on a spawned attack effect (a "slash") rather than on the attacker's body — this
    /// project's attack effects are themselves the hitbox, since different attacks need
    /// differently shaped/sized/timed ones rather than sharing one fixed collider on the
    /// attacker. Carries no damage numbers itself: _attackId just looks one up on the attacker's
    /// the CombatActionController's mount at the moment of impact (see
    /// CombatActionController.CreateHit).
    ///
    /// Effects are pooled, so this can't hold a baked-in attacker reference —
    /// CombatActionController.Perform() calls SetSource()/SetAttackId() right after
    /// spawning one. IPoolBehavior.OnSpawn is how it forgets who it already hit between reuses
    /// (see BBUnity.Pools.PoolBehavior).
    ///
    /// Dimension-agnostic on purpose — no physics/collision detection lives here, since that's
    /// inherently 2D- or 3D-specific (Collider2D vs Collider, OnTriggerEnter2D vs
    /// OnTriggerEnter). See CombatActionCollider2D for the 2D implementation; a subclass just needs to
    /// call ProcessHit() from whatever collision callback its dimension uses.
    /// </summary>
    public abstract class CombatActionCollider : MonoBehaviour, IPoolBehavior {

        private static readonly BBUnity.Diagnostics.LogChannel Channel = new BBUnity.Diagnostics.LogChannel("Combat");

        // Always set at runtime via SetAttackId() (see CombatActionController.Perform) — not [SerializeField],
        // there's nothing to configure by hand in the Editor.
        private string _attackId;

        private GameObject _source;
        private readonly HashSet<CombatActionReceiver> _hitReceivers = new HashSet<CombatActionReceiver>();

        public void SetSource(GameObject source) {
            _source = source;
        }

        public void SetAttackId(string attackId) {
            _attackId = attackId;
        }

        /// <summary>
        /// Call this from whatever collision/trigger callback the concrete dimension uses, with
        /// whatever GameObject was hit, and the point of contact if the collision gave one.
        /// </summary>
        protected void ProcessHit(GameObject other, Vector3? contactPoint = null) {
            if (_source == null) {
                Game.Log.Warning(Channel, "CombatActionCollider on '{0}' has no source set — SetSource() must be called before it can register hits (see CombatActionController.Perform).", gameObject.name);
                return;
            }

            if (other == _source) { return; }

            CombatActionReceiver receiver = other.GetComponentInParent<CombatActionReceiver>();
            if (receiver == null || _hitReceivers.Contains(receiver)) { return; }

            CombatActionController attacker = _source.GetComponent<CombatActionController>();
            if (attacker == null) {
                Game.Log.Warning(Channel, "CombatActionCollider on '{0}' has a source ('{1}') with no CombatActionController — it can't deal damage.", gameObject.name, _source.name);
                return;
            }

            _hitReceivers.Add(receiver);

            HitInfo hit = attacker.CreateHit(_attackId);
            if (contactPoint.HasValue) { hit = hit.WithPoint(contactPoint.Value); }

            // With no model on either side there are no teams to ask, so the hit lands as it always did.
            HitLanding.TryLand(attacker.Model, receiver, hit);
        }

        public void OnCreate(PoolBehavior behavior) { }

        public void OnSpawn(PoolBehavior behavior) {
            _hitReceivers.Clear();
        }

        public void OnReturn(PoolBehavior behavior) {
            _source = null;
        }
    }
}
