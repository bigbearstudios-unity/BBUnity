using UnityEngine;
using UnityEngine.Serialization;
using BBUnity.Entities.Building;


namespace BBUnity.Combat {

    /// <summary>
    /// Lives on a hurtbox collider — typically a child of the entity, kept separate from the
    /// main movement collider so it can sit on its own physics layer (a GameObject's layer
    /// applies to every collider on it). Forwards a resolved hit up to the entity's own
    /// DamageController, which is the only thing that knows how to mitigate/apply it —
    /// this class has no combat logic of its own.
    /// </summary>
    [AddComponentMenu("BBUnity/Combat/Combat Action Receiver")]
    [CapabilityComponent]
    public class CombatActionReceiver : MonoBehaviour {

        private static readonly BBUnity.Diagnostics.LogChannel Channel = new BBUnity.Diagnostics.LogChannel("Combat");

        [SerializeField, Tooltip("The DamageController this hurtbox reports hits to. Found automatically (this GameObject or its parents) if left unassigned.")]
        [FormerlySerializedAs("_attributeController")]
        [FormerlySerializedAs("_statisticController")]
        private DamageController _damageController;

        private void Awake() {
            if (_damageController == null) {
                // GetComponentInParent, not GetComponentInChildren: per the class doc comment
                // above, this typically lives on a hurtbox *child* and forwards hits *up* to the
                // entity's own DamageController on the root — GetComponentInChildren
                // can only ever find one further down the hierarchy from here, never on an
                // ancestor, so it silently never matched that shape at all.
                _damageController = GetComponentInParent<DamageController>();
            }

            if (_damageController == null) {
                Game.Log.Warning(Channel, "CombatActionReceiver on '{0}' has no DamageController assigned or found on itself/its parents.", gameObject.name);
            }
        }

        /// <summary>The model of the entity this hurtbox belongs to, or null when it has none.</summary>
        public BBUnity.Entities.EntityModel Model => _damageController != null ? _damageController.Model : null;

        public void ReceiveHit(HitInfo hit) {
            if (_damageController == null) {
                Game.Log.Warning(Channel, "CombatActionReceiver on '{0}' received a hit but has no DamageController — it was ignored.", gameObject.name);
                return;
            }

            _damageController.Receive(hit);
        }
    }
}
