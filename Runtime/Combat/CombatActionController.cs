using System;
using System.Collections.Generic;
using BBUnity.Combat.Delivery;
using BBUnity.Entities;
using BBUnity.Statistics;
using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>
    /// The acting side of combat on an entity: the actions it knows, their cooldowns and the mounts that say where each one spawns
    /// from. The logic is the entity model's <see cref="CombatActionState"/> (so a grant, a status effect or a test use the same road);
    /// this component adds the scene side: the mounts, and the entity's own actions known from the start. An entity with only this is
    /// a turret.
    /// <para>
    /// <see cref="Perform(CombatActionMount, float?)"/> uses the action (cost, cooldown), spawns the mount's collider (pooled, through the
    /// required <see cref="PooledEffectController"/>) at its spawn point, stamped so it calls <see cref="CreateHit(string)"/> at contact, and
    /// raises <see cref="Performed"/>. An animation event calls <see cref="PerformAction"/> with the mount's name. The collider prefab lives on
    /// the mount until the delivery trait exists (Todos 5.8).
    /// </para>
    /// </summary>
    [AddComponentMenu("BBUnity/Combat/Combat Action Controller")]
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(PooledEffectController))]
    public class CombatActionController : StatisticController {

        [SerializeField, Tooltip("The actions this entity can do from the start, and where each spawns from. Each is known with the entity itself as its source.")]
        private List<CombatActionMount> _mounts = new List<CombatActionMount>();

        private static readonly BBUnity.Diagnostics.LogChannel Channel = new BBUnity.Diagnostics.LogChannel("Combat");

        private bool _mountsKnown;
        private PooledEffectController _pooledEffects;

        /// <summary>An action was used through a mount: the mount, and where it spawns from.</summary>
        public event Action<CombatActionMount> Performed;

        public IReadOnlyList<CombatActionMount> Mounts => _mounts;

        /// <summary>The entity's action state, with the mounts' actions known. Null when the entity has no model.</summary>
        public CombatActionState Actions {
            get {
                var model = Model;
                if (model == null) return null;
                if (!_mountsKnown) {
                    _mountsKnown = true;
                    foreach (var mount in _mounts) {
                        if (mount != null && mount.Action != null) model.Actions.AddKnownAction(mount.Action, model.Id);
                    }
                }
                return model.Actions;
            }
        }

        /// <summary>
        /// Adds a mount at runtime (a debug bench, an ability the entity is given), replacing a mount of the same name. Its action is known
        /// from now on, with the entity as its source.
        /// </summary>
        public CombatActionMount AddMount(CombatActionMount mount) {
            if (mount == null) throw new ArgumentNullException(nameof(mount));
            for (var i = 0; i < _mounts.Count; i++) {
                if (_mounts[i] != null && _mounts[i].Name == mount.Name) { _mounts[i] = mount; return Know(mount); }
            }
            _mounts.Add(mount);
            return Know(mount);
        }

        private CombatActionMount Know(CombatActionMount mount) {
            // Before the first use the list is read as a whole; after it each new mount is taught as it arrives.
            var model = Model;
            if (_mountsKnown && model != null && mount.Action != null) model.Actions.AddKnownAction(mount.Action, model.Id);
            return mount;
        }

        /// <summary>The mount with this name (what an animation event passes), or null.</summary>
        public CombatActionMount FindMount(string name) {
            foreach (var mount in _mounts) {
                if (mount != null && mount.Name == name) return mount;
            }
            return null;
        }

        /// <summary>Whether the action can be used now. <paramref name="distance"/> is how far the target is; leave it out to skip the range check.</summary>
        public bool CanUse(CombatActionDefinition action, float? distance = null) {
            var actions = Actions;
            return actions != null && actions.CanUse(action, distance);
        }

        public ActionUse Check(CombatActionDefinition action, float? distance = null) {
            var actions = Actions;
            return actions != null ? actions.Check(action, distance) : ActionUse.NotKnown;
        }

        /// <summary>Uses the action without a mount (a parry, a spell with no collider): spends its costs and starts its cooldown. False, changing nothing, when it cannot be used.</summary>
        public bool TryUse(CombatActionDefinition action, float? distance = null) {
            var actions = Actions;
            return actions != null && actions.TryUse(action, distance);
        }

        /// <summary>Teaches the entity an action on behalf of <paramref name="source"/>, for one a state or a grant uses with no mount.</summary>
        public void AddKnownAction(CombatActionDefinition action, BBUnity.Identity.UniqueId source = default) {
            var actions = Actions;
            if (actions != null) actions.AddKnownAction(action, source);
        }

        /// <summary>
        /// Uses the mount's action and spawns its collider. Returns false, changing nothing, when the action cannot be used.
        /// <paramref name="distance"/> is how far the target is; leave it out to skip the range check.
        /// </summary>
        public bool Perform(CombatActionMount mount, float? distance = null) {
            return Perform(mount, distance, null);
        }

        /// <summary>Uses the mount's action on a target (for a direct delivery, which has no space to find one in).</summary>
        public bool PerformOn(CombatActionMount mount, EntityModel target, float? distance = null) {
            return Perform(mount, distance, target);
        }

        private bool Perform(CombatActionMount mount, float? distance, EntityModel target) {
            var actions = Actions;
            if (actions == null || mount == null || !actions.TryUse(mount.Action, distance)) return false;
            Deliver(mount, target);
            Performed?.Invoke(mount);
            return true;
        }

        /// <summary>
        /// Uses an action with no mount (an item's potion, a status effect's explosion, a boss phase): spends its costs and starts its cooldown, then
        /// starts its delivery from the entity itself, or, with none, applies the action to <paramref name="target"/> (the entity itself when null). False,
        /// changing nothing, when the action cannot be used. Not named PerformAction: Unity cannot call an overloaded method from an animation event.
        /// </summary>
        public bool UseAction(CombatActionDefinition action, EntityModel target = null, float? distance = null) {
            var actions = Actions;
            if (actions == null || action == null || !actions.TryUse(action, distance)) return false;

            var delivery = action.Get<IHasDelivery>();
            if (delivery != null && delivery.Delivery != null) {
                Deliver(new CombatActionMount("Use " + action.name, action), target);
            } else {
                ApplyUse(Model, action, target ?? Model, GetComponent<DamageController>());
            }
            return true;
        }

        /// <summary>
        /// An action with no delivery, applied straight to someone: its hit goes through their damage pipeline, so its damage, tags and outcomes all
        /// happen. A hit that deals damage meets the team rules; one that deals none (a potion, a blessing) is a use, and the user chose who it is for.
        /// </summary>
        public static void ApplyUse(EntityModel user, CombatActionDefinition action, EntityModel target, DamageController userController) {
            if (user == null || target == null || action == null) return;

            var hit = user.Actions.CreateHit(action);
            if (hit.Damages != null && hit.Damages.Count > 0 && Game.HasSession) {
                HitLanding.TryLandOn(user, target, hit);
                return;
            }
            var controller = target.View != null ? target.View.GetComponentInChildren<DamageController>() : null;
            if (controller != null) controller.Receive(hit); else target.Damage.Receive(hit);
        }

        /// <summary>The same by mount name: what an animation event calls (Unity passes the event's string). An unknown name is reported.</summary>
        public void PerformAction(string mountName) {
            var mount = FindMount(mountName);
            if (mount == null) {
                Game.Log.Warning(Channel, "CombatActionController on '{0}' has no mount named '{1}'.", gameObject.name, mountName);
                return;
            }
            Perform(mount);
        }

        // The action's delivery starts, aimed the way the entity faces. An action with none still spawns the mount's interim collider (until 5.8's migration has moved it).
        private void Deliver(CombatActionMount mount, EntityModel target) {
            var origin = mount.SpawnPoint != null ? mount.SpawnPoint : transform;
            var delivery = mount.Action != null ? mount.Action.Get<IHasDelivery>() : null;
            if (delivery != null && delivery.Delivery != null) {
                var aim = new Vector3(transform.localScale.x < 0f ? -1f : 1f, 0f, 0f);

                // An entity with a targeting controller aims where it says, and an action that needs a target and was given none uses its target.
                if (_targeting == null) _targeting = GetComponent<Targeting.TargetingController>();
                if (_targeting != null && _targeting.Definition != null) {
                    var aimed = _targeting.Aim;
                    aim = new Vector3(aimed.x, aimed.y, 0f);
                    EntityModel held;
                    if (target == null && _targeting.TryGetTarget(out held)) target = held;
                }
                delivery.Delivery.Start(new DeliveryContext(this, mount, origin, aim, target));
                return;
            }
            SpawnInterim(mount, origin);
        }

        private Targeting.TargetingController _targeting;
        private readonly List<IDeliveryRun> _runs = new List<IDeliveryRun>();

        /// <summary>Keeps a delivery that outlasts the use (a beam, a lingering area) so it can be stopped. A run calls it when it starts.</summary>
        public void Track(IDeliveryRun run) {
            if (run != null && !_runs.Contains(run)) _runs.Add(run);
        }

        /// <summary>A run calls it when it ends.</summary>
        public void Untrack(IDeliveryRun run) {
            _runs.Remove(run);
        }

        /// <summary>Whether a delivery of the action (any action when null) is still running.</summary>
        public bool IsDelivering(CombatActionDefinition action = null) {
            for (var i = 0; i < _runs.Count; i++) if (action == null || _runs[i].Action == action) return true;
            return false;
        }

        /// <summary>Stops the running deliveries of the action, or all of them when null (a beam switches off when the button is released or the entity is staggered).</summary>
        public void StopDeliveries(CombatActionDefinition action = null) {
            for (var i = _runs.Count - 1; i >= 0; i--) {
                if (i >= _runs.Count) continue;
                var run = _runs[i];
                if (action == null || run.Action == action) run.Stop();
            }
        }

        private void OnDisable() {
            StopDeliveries();
        }

        private void SpawnInterim(CombatActionMount mount, Transform origin) {
            if (mount.Collider == null) return;
            var instance = SpawnPooled(mount.Name, mount.Collider.gameObject, origin.position);
            if (instance == null) return;
            var collider = instance.GetComponent<CombatActionCollider>();
            collider.SetAttackId(mount.Name);
            collider.SetSource(gameObject);
        }

        /// <summary>A pooled spawn through this entity's <see cref="PooledEffectController"/>, which scales it to the entity. Null (with a warning) when the entity has none.</summary>
        public GameObject SpawnPooled(string name, GameObject prefab, Vector3 position) {
            if (_pooledEffects == null) _pooledEffects = GetComponent<PooledEffectController>();
            if (_pooledEffects == null) {
                Game.Log.Warning(Channel, "CombatActionController on '{0}' has no PooledEffectController, so '{1}' spawned nothing.", gameObject.name, name);
                return null;
            }
            return _pooledEffects.Spawn(name, prefab, position);
        }

        public HitInfo CreateHit(CombatActionDefinition action) {
            var actions = Actions;
            return actions != null ? actions.CreateHit(action) : new HitInfo(System.Array.Empty<StatisticDamage>());
        }

        /// <summary>The hit of the named mount's action: what a collider calls at contact. An empty hit (and a warning) for an unknown name.</summary>
        public HitInfo CreateHit(string mountName) {
            var mount = FindMount(mountName);
            if (mount == null || mount.Action == null) {
                Game.Log.Warning(Channel, "CombatActionController on '{0}' has no mount named '{1}' with an action.", gameObject.name, mountName);
                return new HitInfo(System.Array.Empty<StatisticDamage>());
            }
            return CreateHit(mount.Action);
        }
    }
}
