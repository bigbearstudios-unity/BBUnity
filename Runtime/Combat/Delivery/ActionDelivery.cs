using System;
using BBUnity.Composition;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// What a delivery needs to start: the controller that performs the action, the mount it was performed from, where it comes from and
    /// which way it aims. The aim is the way the entity faces until the input aim resolvers exist (Phase 6).
    /// </summary>
    public readonly struct DeliveryContext {

        public DeliveryContext(CombatActionController controller, CombatActionMount mount, Transform origin, Vector3 aim, BBUnity.Entities.EntityModel target = null) {
            Target = target;
            Controller = controller;
            Mount = mount;
            Origin = origin;
            Aim = aim;
        }

        public CombatActionController Controller { get; }

        public CombatActionMount Mount { get; }

        /// <summary>Where the delivery spawns: the mount's spawn point, or the entity itself.</summary>
        public Transform Origin { get; }

        /// <summary>The direction the action aims (a unit vector).</summary>
        public Vector3 Aim { get; }

        /// <summary>The entity the action was performed on, for a delivery that needs one (<see cref="DirectDelivery"/>). Null otherwise.</summary>
        public BBUnity.Entities.EntityModel Target { get; }

        public CombatActionDefinition Action => Mount.Action;
    }

    /// <summary>
    /// How an action reaches what it hits: a swing's collider, a projectile, later a ray, a beam or an area. One class per way, found through the
    /// type index; a new way is a new class and the controller and the damage pipeline never change. A delivery holds only data (it is shared by
    /// everything that uses the action): what it spawns carries the state of one use, and finds its contacts through
    /// <see cref="ISpatialQuery"/>. A contact becomes a hit at the moment it lands (<see cref="HitLanding"/>).
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class ActionDelivery {

        [SerializeField, Tooltip("An effect that plays where the delivery starts (a muzzle flash, a wind-up puff). Empty plays none.")]
        private Content.AssetRef<GameObject> _startEffect;

        /// <summary>Starts one use: spawns what carries the action to its targets.</summary>
        public void Start(in DeliveryContext context) {
            PlayStartEffect(context);
            Begin(context);
        }

        /// <summary>The delivery's own start.</summary>
        protected abstract void Begin(in DeliveryContext context);

        private void PlayStartEffect(in DeliveryContext context) {
            if (!_startEffect.HasValue) return;
            GameObject prefab;
            if (!DeliveryContent.TryLoad(_startEffect, out prefab)) return;
            context.Controller.SpawnPooled("Start " + prefab.name, prefab, context.Origin.position);
        }
    }

    /// <summary>The contract of the <see cref="Delivers"/> trait.</summary>
    [TraitContract]
    public interface IHasDelivery {
        ActionDelivery Delivery { get; }
    }

    /// <summary>How the action reaches its targets (a swing's collider, a projectile). An action with none delivers nothing of its own.</summary>
    [Serializable]
    public sealed class Delivers : ActionTrait, IHasDelivery {

        [SerializeReference] private ActionDelivery _delivery;

        public Delivers() { }

        public Delivers(ActionDelivery delivery) { _delivery = delivery; }

        public ActionDelivery Delivery => _delivery;
    }
}
