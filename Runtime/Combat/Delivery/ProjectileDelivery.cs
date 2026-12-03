using System;
using BBUnity.Pools;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// Fires the projectiles of a <see cref="ProjectileDefinition"/> from the mount's spawn point, along the entity's aim: one, or a volley spread over an
    /// arc and staggered in time. Each is a pooled <see cref="ProjectileBody"/> in the session's shared pool, moved by the tick service.
    /// </summary>
    [Serializable]
    public sealed class ProjectileDelivery : ActionDelivery {

        [SerializeField, Tooltip("What is fired, how it flies and how many per use.")]
        private ProjectileDefinition _projectile;

        public ProjectileDelivery() { }

        public ProjectileDelivery(ProjectileDefinition projectile) { _projectile = projectile; }

        public ProjectileDefinition Projectile => _projectile;

        protected override void Begin(in DeliveryContext context) {
            if (_projectile == null || !Game.HasSession) return;
            ProjectileVolley.Fire(Game.Session, _projectile, context);
        }
    }

    /// <summary>
    /// One use of a projectile delivery: launches the first at once and the rest on their stagger, each from where the muzzle is at that moment.
    /// Plain logic (a tickable that removes itself when it is done); the angles come from the arc, plus a jitter from the combat random stream.
    /// </summary>
    public sealed class ProjectileVolley : ITickable {

        private static readonly BBUnity.Diagnostics.LogChannel Channel = new BBUnity.Diagnostics.LogChannel("Combat");

        private readonly GameSession _session;
        private readonly ProjectileDefinition _definition;
        private readonly GameObject _prefab;
        private readonly CombatActionController _source;
        private readonly CombatActionDefinition _action;
        private readonly Transform _origin;
        private readonly Vector3 _aim;
        private int _next;
        private float _clock;
        private TickHandle _handle;

        private ProjectileVolley(GameSession session, ProjectileDefinition definition, GameObject prefab, in DeliveryContext context) {
            _session = session;
            _definition = definition;
            _prefab = prefab;
            _source = context.Controller;
            _action = context.Action;
            _origin = context.Origin;
            _aim = context.Aim;
        }

        /// <summary>Fires the use. Nothing is fired (with a warning) when the prefab is not loaded.</summary>
        public static void Fire(GameSession session, ProjectileDefinition definition, in DeliveryContext context) {
            GameObject prefab;
            if (!DeliveryContent.TryLoad(definition.Prefab, out prefab)) return;

            var volley = new ProjectileVolley(session, definition, prefab, context);
            volley.Launch();
            if (volley._next < definition.Count) {
                volley._handle = session.Ticks.Register(volley, TickPhase.Movement, TickRate.EveryTick, default, session.Lifetime);
            }
        }

        public void Tick(in TickInfo info) {
            _clock += info.Delta;
            while (_next < _definition.Count && _clock >= _next * _definition.StaggerSeconds) Launch();
            if (_next >= _definition.Count) _handle.Unregister();
        }

        // Fires every shot that is due: the first (and all of them when there is no stagger) the moment the use starts.
        private void Launch() {
            do {
                FireOne(_next++);
            } while (_next < _definition.Count && _definition.StaggerSeconds <= 0f);
        }

        private void FireOne(int index) {
            // The firer may be gone by a later shot of the volley.
            if (_source == null || _origin == null) { _next = _definition.Count; return; }

            var pool = PoolFor(_session, _definition, _prefab);
            var behavior = pool.Spawn();
            if (behavior == null) {
                Game.Log.Warning(Channel, "The pool of projectile '{0}' is full ({1} in flight), so a shot was not fired.", _definition.name, pool.MaximumSize);
                return;
            }

            var body = behavior.GetComponent<ProjectileBody>();
            if (body == null) {
                Game.Log.Warning(Channel, "The projectile prefab '{0}' has no ProjectileBody, so it can't fly.", _prefab.name);
                behavior.ReturnToPool();
                return;
            }

            var count = _definition.Count;
            var angle = count > 1 ? -_definition.SpreadDegrees * 0.5f + _definition.SpreadDegrees * index / (count - 1) : 0f;
            if (_definition.JitterDegrees > 0f) angle += _session.Random.Stream("combat").Range(-_definition.JitterDegrees, _definition.JitterDegrees);
            var heading = Quaternion.Euler(0f, 0f, angle) * _aim;

            body.Launch(_definition, _source, _action, _origin.position, heading);
        }

        private static ObjectPoolReference PoolFor(GameSession session, ProjectileDefinition definition, GameObject prefab) {
            var name = "Projectile " + definition.name;
            var existing = session.Pools.Find(name);
            if (existing != null) return existing;
            return session.Pools.Register(PoolScope.Session, new ObjectPoolReference(name, prefab, definition.PoolStartingSize, definition.PoolMaximumSize));
        }
    }
}
