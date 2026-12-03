using System;
using BBUnity.Content;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// A swing: spawns the collider prefab (a "slash") at the mount's spawn point, which makes the hit itself when it touches a hurtbox
    /// (<see cref="CombatActionCollider"/>). This is how the entity's attacks have always worked, moved onto the action.
    /// </summary>
    [Serializable]
    public sealed class MeleeDelivery : ActionDelivery {

        private static readonly BBUnity.Diagnostics.LogChannel Channel = new BBUnity.Diagnostics.LogChannel("Combat");

        [SerializeField, Tooltip("The collider prefab spawned for each swing. It needs a CombatActionCollider.")]
        private AssetRef<GameObject> _collider;

        public MeleeDelivery() { }

        public MeleeDelivery(AssetRef<GameObject> collider) { _collider = collider; }

        public AssetRef<GameObject> Collider => _collider;

        protected override void Begin(in DeliveryContext context) {
            GameObject prefab;
            if (!DeliveryContent.TryLoad(_collider, out prefab)) return;

            var instance = context.Controller.SpawnPooled(context.Mount.Name, prefab, context.Origin.position);
            if (instance == null) return;

            var collider = instance.GetComponent<CombatActionCollider>();
            if (collider == null) {
                Game.Log.Warning(Channel, "The collider prefab '{0}' of action '{1}' has no CombatActionCollider, so it can't hit anything.", prefab.name, context.Action.name);
                return;
            }
            collider.SetAttackId(context.Mount.Name);
            collider.SetSource(context.Controller.gameObject);
        }
    }
}
