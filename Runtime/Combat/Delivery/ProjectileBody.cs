using System.Collections.Generic;
using BBUnity.Combat.Targeting;
using BBUnity.Entities;
using BBUnity.Identity;
using BBUnity.Pools;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// The scene part of one projectile in flight (a pooled object): it is moved by the tick service in the movement phase, not by physics,
    /// sweeping each step through <see cref="ProjectileFlight"/>. It answers the flight's questions about contacts (a hurtbox, the firer, the
    /// world), lands hits through <see cref="HitLanding"/> (so the team rules apply as to a swing), and goes back to its pool when the flight ends.
    /// <para>
    /// A dimension subclass places the object (<c>ProjectileBody2D</c>). The prefab needs one of those and nothing else; it is not a rigidbody.
    /// Its collision layers must name only the hurtboxes and the ground: anything else a sweep touches counts as a surface.
    /// </para>
    /// </summary>
    public abstract class ProjectileBody : MonoBehaviour, IPoolBehavior, ITickable, IProjectileContacts, IProjectileSeeker {

        private ProjectileDefinition _definition;
        private ProjectileFlight _flight;
        private CombatActionController _source;
        private CombatActionDefinition _action;
        private EntityModel _attackerModel;
        private UniqueId _attackerId;
        private HitInfo _launchHit;
        private float _ownerGrace;
        private UnityEngine.SceneManagement.Scene _firedIn;
        private TickHandle _tick;
        private readonly HashSet<GameObject> _touched = new HashSet<GameObject>();
        private readonly SpatialHit[] _buffer = new SpatialHit[16];

        // Homing: who it chases, and how long it has been without one.
        private readonly TargetingContext _seekContext = new TargetingContext();
        private readonly TargetGatherer _gatherer = new TargetGatherer();
        private readonly System.Collections.Generic.List<TargetCandidate> _candidates = new System.Collections.Generic.List<TargetCandidate>();
        private EntityRef _chased;
        private float _searchIn;
        private float _lostFor;

        /// <summary>True from <see cref="Launch"/> until the flight ends.</summary>
        public bool IsFlying => _flight != null && !_flight.IsFinished;

        public ProjectileFlight Flight => _flight;

        /// <summary>Places the object at a position, facing a heading, in the dimension's plane.</summary>
        protected abstract void ApplyPose(Vector2 position, Vector2 heading);

        /// <summary>Starts the flight. Call it right after spawning the projectile from its pool.</summary>
        public void Launch(ProjectileDefinition definition, CombatActionController source, CombatActionDefinition action, Vector2 position, Vector2 heading) {
            _definition = definition;
            _source = source;
            _action = action;
            _attackerModel = source != null ? source.Model : null;
            _attackerId = _attackerModel != null ? _attackerModel.Id : default;
            _ownerGrace = definition.IgnoreOwnerSeconds;
            _touched.Clear();
            _firedIn = source != null ? source.gameObject.scene : default;

            // The numbers as they are now: an AtLaunch projectile keeps them, and an AtImpact one falls back to them when its firer has gone.
            _launchHit = source != null ? source.CreateHit(action) : new HitInfo(System.Array.Empty<StatisticDamage>());

            _flight = new ProjectileFlight(definition, position, heading);
            _chased = default;
            _searchIn = 0f;
            _lostFor = 0f;
            if (definition.Homing.Enabled) _flight.Seeker = this;
            ApplyPose(position, _flight.Heading);

            var session = Game.Session;
            _tick = session.Ticks.Register(this, TickPhase.Movement, TickRate.EveryTick, default, session.Lifetime);
            Game.Events.Publish(new ProjectileSpawned(_attackerId, action != null ? action.Id : default, new Vector3(position.x, position.y, 0f)));
        }

        public void Tick(in TickInfo info) {
            if (_flight == null || _flight.IsFinished) return;

            // The level it was fired in has unloaded: the pool lives in the shell scene, so nothing else would end it.
            if (_firedIn.IsValid() && !_firedIn.isLoaded) { Release(); return; }

            _ownerGrace -= info.Delta;
            if (_definition.Homing.Enabled) Seek(info.Delta);
            var ignore = _source != null ? _source.gameObject : null;
            var filter = new QueryFilter(_definition.CollisionLayers, _definition.IncludeTriggers, ignore);
            _flight.Step(info.Delta, Game.Session.Spatial, filter, _buffer, this);
            ApplyPose(_flight.Position, _flight.Heading);

            if (_flight.IsFinished) Finish();
        }

        /// <summary>The point to turn toward: where the chased entity is, if it is still there.</summary>
        public bool TryGetPoint(out Vector2 point) {
            EntityModel model;
            if (Chased(out model)) {
                point = model.View.transform.position;
                return true;
            }
            point = default;
            return false;
        }

        private bool Chased(out EntityModel model) {
            model = null;
            return !_chased.IsNull && Game.HasSession && _chased.TryGet(Game.Session.Identities, out model) && model.IsAlive && model.View != null;
        }

        // Keeps a target, and looks for one on an interval while it has none: the firer's own first, then the selector's pick.
        private void Seek(float delta) {
            var homing = _definition.Homing;
            EntityModel held;
            if (Chased(out held)) {
                _lostFor = 0f;
                return;
            }
            if (!_chased.IsNull) {
                _lostFor += delta;
                if (_lostFor < homing.LoseAfterSeconds) return;
                _chased = default;
            }

            _searchIn -= delta;
            if (_searchIn > 0f || _attackerModel == null) return;
            _searchIn = homing.SearchInterval;

            if (homing.PreferFirersTarget && _source != null) {
                var targeting = _source.GetComponent<TargetingController>();
                EntityModel firers;
                if (targeting != null && targeting.TryGetTarget(out firers) && firers.IsAlive && firers.View != null) {
                    _chased = new EntityRef(firers);
                    return;
                }
            }

            var session = Game.Session;
            _seekContext.Self = _attackerModel;
            _seekContext.Origin = _flight.Position;
            _seekContext.Aim = _flight.Heading;
            _seekContext.AcquireRange = homing.Filter.Range;
            _seekContext.Random = session.Random.Stream("combat");
            _gatherer.Gather(session, _seekContext, homing.Filter, homing.Filter.Range, null, _candidates);
            var pick = homing.Selector.Choose(_seekContext, _candidates);
            if (pick >= 0) _chased = new EntityRef(_candidates[pick].Model);
        }

        public ContactKind Classify(in SpatialHit hit) {
            var receiver = hit.Receiver != null ? hit.Receiver.GetComponentInParent<CombatActionReceiver>() : null;
            if (receiver == null) return ContactKind.Surface;
            if (_touched.Contains(receiver.gameObject)) return ContactKind.Ignore;

            // Its own firer is passed through for a moment after launch; after that the team rules decide (SelfDamage).
            if (_ownerGrace > 0f && _attackerModel != null && receiver.Model == _attackerModel) return ContactKind.Ignore;
            return ContactKind.Receiver;
        }

        public bool Land(in SpatialHit hit) {
            var receiver = hit.Receiver.GetComponentInParent<CombatActionReceiver>();
            _touched.Add(receiver.gameObject);

            var landed = HitLanding.TryLand(_attackerModel, receiver, HitNow(), hit.Point);
            if (landed) {
                var target = receiver.Model != null ? receiver.Model.Id : default;
                Game.Events.Publish(new ProjectileHit(_attackerId, target, hit.Point));
            }
            return landed;
        }

        // A swing reads the attacker when it lands; so does an AtImpact projectile, while its firer is still there.
        private HitInfo HitNow() {
            if (_definition.Snapshot == DamageSnapshot.AtImpact && _source != null) return _source.CreateHit(_action);
            return _launchHit;
        }

        private void Finish() {
            Game.Events.Publish(new ProjectileExpired(_attackerId, _flight.End, new Vector3(_flight.Position.x, _flight.Position.y, 0f)));
            if (_definition.Detonates(_flight.End)) _definition.Detonation.DetonateAt(_source, _action, _flight.Position, _flight.Heading);
            Release();
        }

        private void Release() {
            var pooled = GetComponent<PoolBehavior>();
            if (pooled != null) {
                pooled.ReturnToPool();
            } else {
                gameObject.SetActive(false);
            }
        }

        public void OnCreate(PoolBehavior behavior) { }

        public void OnSpawn(PoolBehavior behavior) { }

        public void OnReturn(PoolBehavior behavior) {
            _tick.Unregister();
            _tick = default;
            _flight = null;
            _source = null;
            _action = null;
            _attackerModel = null;
            _touched.Clear();
        }
    }
}
