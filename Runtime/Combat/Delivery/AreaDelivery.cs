using System;
using System.Collections.Generic;
using BBUnity.Content;
using BBUnity.Entities;
using BBUnity.StatusEffects;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>How cover affects an area.</summary>
    public enum LineOfSight {
        /// <summary>Cover does not matter.</summary>
        None,
        /// <summary>Anything behind cover is not hit.</summary>
        Required,
        /// <summary>Anything behind cover takes a share of the damage.</summary>
        Partial
    }

    /// <summary>
    /// A shape resolved at a point, once (an explosion, a ground slam) or as a lingering zone that pulses (a poison cloud, an aura). An optional wind-up
    /// shows a telegraph drawn from the same shape as the hit. Damage falls off with distance from the centre, cover can block or halve it, and the
    /// nearest targets win when the number is capped. A zone can also apply a status effect to whatever is inside, removed when it leaves.
    /// Hits are said to land at the centre, so a knockback set to <c>FromAreaCentre</c> pushes outward.
    /// </summary>
    [Serializable]
    public sealed class AreaDelivery : ActionDelivery {

        [SerializeField] private AreaShape _shape = new AreaShape();
        [SerializeField, Tooltip("Where the centre is from the spawn point (x is mirrored when the entity faces left).")] private Vector2 _offset;
        [SerializeField, Tooltip("The area moves with the entity (an aura) instead of staying where it started.")] private bool _attached;

        [Header("Timing")]
        [SerializeField, Min(0f), Tooltip("Wind-up seconds before it first resolves. The telegraph shows during it.")] private float _delaySeconds;
        [SerializeField, Min(0f), Tooltip("How long it lingers after it first resolves. 0 resolves once.")] private float _durationSeconds;
        [SerializeField, Min(0.02f), Tooltip("Seconds between pulses of a lingering area.")] private float _tickInterval = 0.5f;
        [SerializeField, Tooltip("Shown during the wind-up, sized and placed from the shape. A prefab one unit across.")] private AssetRef<GameObject> _telegraph;
        [SerializeField, Tooltip("Played at the centre each time it resolves.")] private AssetRef<GameObject> _burstEffect;
        [SerializeField, Tooltip("The burst effect is sized and turned to the shape, like the telegraph (an effect drawn as a unit shape). Off leaves it as authored.")] private bool _burstFitsShape;

        [Header("Targets")]
        [SerializeField] private LayerMask _targetLayers = ~0;
        [SerializeField] private bool _includeTriggers = true;
        [SerializeField, Min(0), Tooltip("The most it hits per pulse, nearest first. 0 is no limit.")] private int _maxTargets;
        [SerializeField] private Falloff _falloff = new Falloff();
        [SerializeField] private LineOfSight _lineOfSight;
        [SerializeField, Tooltip("What blocks a view: the ground and walls, not the hurtboxes.")] private LayerMask _blockerLayers;
        [SerializeField, Range(0f, 1f), Tooltip("Partial cover: the share of the damage that still gets through.")] private float _coverShare = 0.5f;

        [Header("Status effect")]
        [SerializeField, Tooltip("Applied to what the area hits (a slow field). Empty applies none.")] private StatusEffectDefinition _statusEffect;
        [SerializeField, Tooltip("A lingering area takes the effect off what leaves it, and off everything when it ends.")] private bool _removeOnLeave = true;

        public AreaDelivery() { }

        public AreaDelivery(AreaShape shape) { _shape = shape; }

        public AreaShape Shape => _shape;
        public Vector2 Offset => _offset;
        public bool BurstFitsShape => _burstFitsShape;
        public bool Attached => _attached;
        public float DelaySeconds => _delaySeconds;
        public float DurationSeconds => _durationSeconds;
        public float TickInterval => _tickInterval;
        public LayerMask TargetLayers => _targetLayers;
        public bool IncludeTriggers => _includeTriggers;
        public int MaxTargets => _maxTargets;
        public Falloff Falloff => _falloff;
        public LineOfSight LineOfSight => _lineOfSight;
        public LayerMask BlockerLayers => _blockerLayers;
        public float CoverShare => _coverShare;
        public StatusEffectDefinition StatusEffect => _statusEffect;
        public bool RemoveOnLeave => _removeOnLeave;

        /// <summary>
        /// Resolves this area at a fixed point for an action's firer (a projectile's detonation). It never follows anything, so what carried it may go
        /// back to its pool at once. Does nothing when the firer or the session has gone.
        /// </summary>
        public void DetonateAt(CombatActionController source, CombatActionDefinition action, Vector2 point, Vector2 aim) {
            if (source == null || action == null || !Game.HasSession) return;

            GameObject telegraph = null;
            GameObject prefab;
            var run = new AreaRun(this, Game.Session, source, action, point, aim);
            if (_delaySeconds > 0f && _telegraph.HasValue && DeliveryContent.TryLoad(_telegraph, out prefab)) {
                telegraph = source.SpawnPooled("Telegraph " + prefab.name, prefab, run.Centre);
            }
            GameObject burst = null;
            if (_burstEffect.HasValue) DeliveryContent.TryLoad(_burstEffect, out burst);
            run.Begin(telegraph, burst);
        }

        protected override void Begin(in DeliveryContext context) {
            if (!Game.HasSession) return;

            GameObject telegraph = null;
            GameObject prefab;
            var run = new AreaRun(this, Game.Session, context);
            if (_delaySeconds > 0f && _telegraph.HasValue && DeliveryContent.TryLoad(_telegraph, out prefab)) {
                telegraph = context.Controller.SpawnPooled("Telegraph " + prefab.name, prefab, run.Centre);
            }
            GameObject burst = null;
            if (_burstEffect.HasValue) DeliveryContent.TryLoad(_burstEffect, out burst);
            run.Begin(telegraph, burst);
        }
    }

    /// <summary>
    /// Resolves an area's pulse as plain logic: everything the shape's bounds touch, cut to the shape exactly, nearest first, with cover and falloff,
    /// up to the target cap. The scene never needs to be asked; a test answers the spatial query from a list.
    /// </summary>
    public static class AreaResolver {

        /// <summary>Lands one pulse of <paramref name="area"/> at <paramref name="centre"/>. Returns how many hits landed (those that landed are in <paramref name="contacts"/>).</summary>
        public static int Pulse(AreaDelivery area, ISpatialQuery spatial, Vector2 centre, Vector2 aim, GameObject ignore, DeliveryContacts contacts) {
            contacts.Reset();
            contacts.IgnoreOwner = false;
            contacts.PointOverride = new Vector3(centre.x, centre.y, 0f);

            var buffer = DeliveryBuffers.Rent();
            var sight = DeliveryBuffers.Rent();
            try {
                var filter = new QueryFilter(area.TargetLayers, area.IncludeTriggers, null);
                var count = spatial.Overlap(area.Shape.Bounds(centre, aim), filter, buffer);
                SortNearestFirst(buffer, count);

                var extent = Mathf.Max(area.Shape.Extent, 0.0001f);
                var cover = new QueryFilter(area.BlockerLayers, false, null);
                for (var i = 0; i < count; i++) {
                    var hit = buffer[i];
                    if (contacts.Classify(hit) != ContactKind.Receiver) continue;
                    if (!area.Shape.Contains(centre, aim, hit.Point)) continue;

                    var share = area.Falloff.Evaluate(hit.Distance / extent);
                    if (area.LineOfSight != LineOfSight.None && Blocked(spatial, centre, hit.Point, cover, sight)) {
                        if (area.LineOfSight == LineOfSight.Required) continue;
                        share *= area.CoverShare;
                    }

                    contacts.Scale = share;
                    if (contacts.Land(hit) && area.MaxTargets > 0 && contacts.Landed >= area.MaxTargets) break;
                }
            } finally {
                DeliveryBuffers.Return(buffer);
                DeliveryBuffers.Return(sight);
            }
            return contacts.Landed;
        }

        private static bool Blocked(ISpatialQuery spatial, Vector2 from, Vector2 to, in QueryFilter cover, SpatialHit[] buffer) {
            var along = to - from;
            var distance = along.magnitude;
            if (distance <= 0.001f) return false;
            // Stop just short of the target so the ground under a standing receiver is not cover.
            return spatial.Sweep(SpatialShape.Circle(from, 0f), along / distance, distance - 0.001f, cover, buffer) > 0;
        }

        private static void SortNearestFirst(SpatialHit[] buffer, int count) {
            for (var i = 1; i < count; i++) {
                var item = buffer[i];
                var j = i - 1;
                while (j >= 0 && buffer[j].Distance > item.Distance) {
                    buffer[j + 1] = buffer[j];
                    j--;
                }
                buffer[j + 1] = item;
            }
        }
    }

    /// <summary>One area in progress: the wind-up, then a pulse at once or on its interval for its duration.</summary>
    public sealed class AreaRun : ITickable, IDeliveryRun {

        private readonly AreaDelivery _area;
        private readonly GameSession _session;
        private readonly CombatActionController _controller;
        private readonly CombatActionDefinition _action;
        private readonly Transform _origin;
        private readonly EntityModel _model;
        private readonly DeliveryContacts _contacts;
        private readonly Dictionary<EntityModel, StatusEffectInstance> _applied = new Dictionary<EntityModel, StatusEffectInstance>();
        private readonly List<EntityModel> _gone = new List<EntityModel>();
        private Vector2 _centre;
        private Vector2 _aim;
        private GameObject _telegraph;
        private GameObject _burst;
        private TickHandle _handle;
        private float _age;
        private float _nextPulse;
        private bool _active;
        private readonly bool _placed;

        /// <summary>An area at a fixed point with no origin to follow (a detonation).</summary>
        public AreaRun(AreaDelivery area, GameSession session, CombatActionController controller, CombatActionDefinition action, Vector2 point, Vector2 aim) {
            _area = area;
            _session = session;
            _controller = controller;
            _action = action;
            _model = controller.Model;
            _aim = aim;
            _placed = true;
            _contacts = new DeliveryContacts(_model, controller.CreateHit(action));
            _centre = point;
        }

        public AreaRun(AreaDelivery area, GameSession session, in DeliveryContext context) {
            _area = area;
            _session = session;
            _controller = context.Controller;
            _action = context.Action;
            _origin = context.Origin;
            _model = context.Controller.Model;
            _aim = context.Aim;
            _contacts = new DeliveryContacts(_model, context.Controller.CreateHit(context.Action));
            _centre = ComputeCentre();
        }

        public CombatActionDefinition Action => _action;

        public bool IsRunning { get; private set; }

        /// <summary>Where the area is centred now.</summary>
        public Vector3 Centre => new Vector3(_centre.x, _centre.y, _origin != null ? _origin.position.z : 0f);

        public void Begin(GameObject telegraph, GameObject burst) {
            _telegraph = telegraph;
            _burst = burst;
            if (_area.DelaySeconds <= 0f) {
                Activate();
                if (!IsRunning) return;
            } else {
                IsRunning = true;
                PoseTelegraph();
            }
            _controller.Track(this);
            _handle = _session.Ticks.Register(this, TickPhase.Movement, TickRate.EveryTick, default, _session.Lifetime);
        }

        public void Tick(in TickInfo info) {
            if (!IsRunning) return;
            if (_controller == null || (!_placed && _origin == null)) { Stop(); return; }

            _age += info.Delta;
            Follow();

            if (!_active) {
                PoseTelegraph();
                if (_age < _area.DelaySeconds) return;
                Activate();
                if (!IsRunning) return;
            }

            if (_area.DurationSeconds <= 0f) return;
            var end = _area.DelaySeconds + _area.DurationSeconds;
            while (IsRunning && _nextPulse <= _age && _nextPulse < end) Pulse();
            if (IsRunning && _age >= end) Stop();
        }

        public void Stop() {
            if (!IsRunning) return;
            IsRunning = false;
            _handle.Unregister();
            DeliveryVisuals.Release(_telegraph);
            _telegraph = null;
            RemoveEffects(_applied.Keys, false);
            _applied.Clear();
            if (_controller != null) _controller.Untrack(this);
        }

        // The wind-up is over: the telegraph goes and the first pulse lands. A one-shot area is finished with it.
        private void Activate() {
            _active = true;
            IsRunning = true;
            DeliveryVisuals.Release(_telegraph);
            _telegraph = null;
            _nextPulse = _area.DelaySeconds;
            Pulse();
            if (_area.DurationSeconds <= 0f) Stop();
        }

        private void Pulse() {
            _nextPulse += _area.TickInterval;
            var landed = AreaResolver.Pulse(_area, _session.Spatial, _centre, _aim, _controller.gameObject, _contacts);

            if (_burst != null) {
                var burst = _controller.SpawnPooled("Burst " + _burst.name, _burst, Centre);
                if (burst != null && _area.BurstFitsShape) DeliveryVisuals.PoseArea(burst, _area.Shape, _centre, _aim);
            }
            ApplyStatusEffects();
            Game.Events.Publish(new AreaTriggered(_model != null ? _model.Id : default, _action.Id, Centre, landed));
        }

        private void ApplyStatusEffects() {
            var effect = _area.StatusEffect;
            if (effect == null) return;

            var applier = _model != null ? _model.Id : default;
            foreach (var model in _contacts.Struck) {
                if (model == null || !model.IsAlive) continue;
                var instance = model.StatusEffects.Apply(effect, applier);
                if (_area.RemoveOnLeave && instance != null) _applied[model] = instance;
            }

            if (!_area.RemoveOnLeave || _applied.Count == 0) return;
            _gone.Clear();
            foreach (var model in _applied.Keys) {
                if (!_contacts.Struck.Contains(model)) _gone.Add(model);
            }
            RemoveEffects(_gone, true);
        }

        private void RemoveEffects(IEnumerable<EntityModel> models, bool forget) {
            var list = new List<EntityModel>(models);
            foreach (var model in list) {
                StatusEffectInstance instance;
                if (_area.RemoveOnLeave && _applied.TryGetValue(model, out instance) && model != null && model.IsAlive) model.StatusEffects.Remove(instance);
                if (forget) _applied.Remove(model);
            }
        }

        // An attached area goes where the entity goes and faces the way it faces; a placed one stays where it started.
        private void Follow() {
            if (_placed || !_area.Attached) return;
            _aim = new Vector2(_controller.transform.localScale.x < 0f ? -1f : 1f, 0f);
            _centre = ComputeCentre();
        }

        private Vector2 ComputeCentre() {
            var facing = _aim.x < 0f ? -1f : 1f;
            var offset = new Vector2(_area.Offset.x * facing, _area.Offset.y);
            return (Vector2)_origin.position + offset;
        }

        private void PoseTelegraph() {
            if (_telegraph != null) DeliveryVisuals.PoseArea(_telegraph, _area.Shape, _centre, _aim);
        }
    }
}
