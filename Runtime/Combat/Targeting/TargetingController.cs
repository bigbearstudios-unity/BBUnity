using System.Collections.Generic;
using BBUnity.Entities;
using BBUnity.Statistics;
using UnityEngine;

namespace BBUnity.Combat.Targeting {

    /// <summary>
    /// What an entity's actions are aimed at: the entity-level controller (one per entity, for the player and for AI alike) that holds the current
    /// <see cref="CombatTarget"/>. It searches on an interval, spread across ticks like perception, runs its <see cref="TargetingDefinition"/>'s
    /// mode over the candidates, and publishes <see cref="TargetAcquired"/>, <see cref="TargetChanged"/> and <see cref="TargetLost"/>. The
    /// entity's <see cref="CombatActionController"/> reads its aim and target when it performs an action.
    /// <para>
    /// The aim comes from an <see cref="IAimSource"/> on the entity (the input aim, Phase 6), else the way it faces. What it can perceive comes from an
    /// <see cref="ICandidateVisibility"/> on the entity, else everything counts as visible; <see cref="IThreatSource"/> feeds <c>HighestThreat</c>.
    /// </para>
    /// </summary>
    [AddComponentMenu("BBUnity/Combat/Targeting Controller")]
    [DefaultExecutionOrder(10)]
    public class TargetingController : StatisticController, ITickable {

        [SerializeField, Tooltip("How this entity picks its target. Empty is aim only.")] private TargetingDefinition _definition;
        [SerializeField, Range(0f, 1f), Tooltip("Scales aim assist: 0 is off, 1 is as authored. An accessibility setting.")] private float _assistScale = 1f;

        private readonly TargetingContext _context = new TargetingContext();
        private readonly TargetGatherer _gatherer = new TargetGatherer();
        private readonly List<TargetCandidate> _candidates = new List<TargetCandidate>();
        private TargetingResolver _resolver;
        private TickHandle _tick;
        private IAimSource _aimSource;
        private ICandidateVisibility _visibility;
        private IThreatSource _threat;

        /// <summary>How this entity picks its target. Setting it drops the held target and starts searching at the new rate.</summary>
        public TargetingDefinition Definition {
            get { return _definition; }
            set {
                _definition = value;
                if (_resolver != null) _resolver.Definition = value;
                Register();
            }
        }

        public float AssistScale {
            get { return _assistScale; }
            set { _assistScale = Mathf.Clamp01(value); }
        }

        /// <summary>The target and the aim as of the last search.</summary>
        public CombatTarget Current => Resolver.Current;

        /// <summary>The direction to fire in now: the entity's own aim, shaped by the mode (bent toward the target, or pointed at it).</summary>
        public Vector2 Aim {
            get {
                if (_definition == null) return RawAim();
                var current = Current;
                Prepare(Model);
                Vector2 point = current.Point;
                EntityModel target;
                if (TryGetTarget(out target) && target.View != null) point = target.View.transform.position;
                return _definition.Mode.ShapeAim(_context, current.HasEntity, point);
            }
        }

        /// <summary>The model of the held target, when there is one and it is still in the world.</summary>
        public bool TryGetTarget(out EntityModel target) {
            target = null;
            var current = Current;
            return current.HasEntity && Game.HasSession && current.Entity.TryGet(Game.Session.Identities, out target);
        }

        /// <summary>Asks a lock-on to move to the next candidate (the target-next intent).</summary>
        public void CycleNext() { Resolver.RequestCycle(1); Refresh(); }

        /// <summary>Asks a lock-on to move to the previous candidate.</summary>
        public void CyclePrevious() { Resolver.RequestCycle(-1); Refresh(); }

        /// <summary>Lets go of the held target (the release intent).</summary>
        public void Release() { Resolver.RequestRelease(); Refresh(); }

        private TargetingResolver Resolver => _resolver ?? (_resolver = new TargetingResolver(_definition));

        protected override void Awake() {
            base.Awake();
            _aimSource = GetComponent<IAimSource>();
            _visibility = GetComponent<ICandidateVisibility>();
            _threat = GetComponent<IThreatSource>();
        }

        private void OnEnable() {
            Register();
        }

        private void Start() {
            if (!_tick.IsRegistered) Register();
        }

        private void OnDisable() {
            _tick.Unregister();
            _tick = default;
            if (_resolver != null && !_resolver.State.Held.IsNull && Game.HasSession) Release();
        }

        private void Register() {
            if (!isActiveAndEnabled || !Game.HasSession || _definition == null) return;
            var model = Model;
            if (model == null) return;

            _tick.Unregister();
            var every = Mathf.Max(1, Mathf.RoundToInt(_definition.SearchInterval / Mathf.Max(Time.fixedDeltaTime, 0.0001f)));
            var session = Game.Session;
            _tick = session.Ticks.Register(this, TickPhase.Brains, TickRate.EveryN(every), model.Id, session.Lifetime);
        }

        public void Tick(in TickInfo info) {
            Refresh();
        }

        /// <summary>Searches now instead of waiting for the next tick.</summary>
        public void Refresh() {
            var model = Model;
            if (model == null || _definition == null || !Game.HasSession) return;

            var session = Game.Session;
            Prepare(model);
            _candidates.Clear();
            if (_definition.Mode.UsesCandidates) {
                _gatherer.Gather(session, _context, _definition.Filter, _definition.SearchRange, _visibility, _candidates);
            }
            Resolver.Update(_context, _candidates, session.Identities, _gatherer.Blocked);
            Publish(model);
        }

        private void Prepare(EntityModel model) {
            _context.Self = model;
            _context.Origin = transform.position;
            _context.Aim = RawAim();
            _context.AcquireRange = _definition != null ? _definition.Filter.Range : 0f;
            _context.Threat = _threat;
            _context.AssistScale = _assistScale;
            _context.Random = Game.HasSession ? Game.Session.Random.Stream("combat") : null;
        }

        private Vector2 RawAim() {
            Vector2 aim;
            if (_aimSource != null && _aimSource.TryGetAim(out aim) && aim.sqrMagnitude > 1e-8f) return aim.normalized;
            return new Vector2(transform.localScale.x < 0f ? -1f : 1f, 0f);
        }

        private void Publish(EntityModel model) {
            var resolver = Resolver;
            switch (resolver.Change) {
                case TargetingChange.Acquired:
                    Game.Events.Publish(new TargetAcquired(model.Id, resolver.Current.Entity.Id));
                    break;
                case TargetingChange.Changed:
                    Game.Events.Publish(new TargetChanged(model.Id, resolver.Previous.Id, resolver.Current.Entity.Id));
                    break;
                case TargetingChange.Lost:
                    Game.Events.Publish(new TargetLost(model.Id, resolver.Previous.Id, resolver.LostReason));
                    break;
            }
        }
    }
}
