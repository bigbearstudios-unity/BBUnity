using UnityEngine;

using System;
using System.Collections.Generic;

using BBUnity.Entities.Internal;
using BBUnity.Input;
using BBUnity.StateMachines;
using BBUnity.StateMachines.Graphs;
using BBUnity.EditorAttributes;

namespace BBUnity.Entities {

    /// <summary>
    /// See <see cref="BBUnity.Input.InputController"/> for the rationale behind
    /// this execution order value and an important caveat about it not being inherited by
    /// concrete subclasses (e.g. PlayerStateController, EnemyStateController).
    /// </summary>
    [AddComponentMenu("BBUnity/Entities/State Controller"), DefaultExecutionOrder(5)]
    public class StateController : EntityController, ITickable {

        /// <summary>
        /// The animation event name auto-fired by this controller once the currently playing
        /// animator state finishes (see UpdateAnimationEndedEvent) — states no longer need a
        /// hand-placed "AnimationEnded" Animation Event at the last frame of every clip. Only
        /// mid-clip signals (e.g. AnimationAllowCancellation, AnimationAllowMovement) still need
        /// one, since those encode a designer-chosen timing window rather than "clip is done".
        /// </summary>
        public const string AnimationEndedEventName = "AnimationEnded";

        /// <summary>
        ///
        /// </summary>
        StateMachine _stateMachine = new StateMachine();

        // Resolved lazily (on first Play() call), not in Awake(): a state machine that never
        // calls PlayAnimation() (e.g. a non-visual entity) shouldn't be forced to have a sibling
        // Animator component just because it has a StateController.
        private Animator _animator;
        private Dictionary<string, bool> _animationEvents = new Dictionary<string, bool>();

        [SerializeField, ReadOnly]
        private string _currentState = "Not Set";

        // Editor-configured states (see StateControllerEditor). This is the preferred way to
        // register states — no subclass/RegisterStates() override required. _defaultState holds
        // a shared reference to whichever entry in _states is marked as the initial state; kept
        // as a reference rather than a list index so it stays correct across reordering.
        [SerializeReference]
        private List<EntityState> _states = new List<EntityState>();

        [SerializeReference]
        private EntityState _defaultState;

        // Authored graphs (Todos 6.8), built into the same machine as the code states above. A state name must not repeat a code state's key.
        [SerializeField, Tooltip("State graphs that run alongside the code states. The first graph's entry state starts the machine when no code state is the default.")]
        private List<StateGraphDefinition> _graphs = new List<StateGraphDefinition>();

        private readonly List<StateGraphRuntime> _graphRuntimes = new List<StateGraphRuntime>();
        private GraphHost _graphHost;

        // Registration (AddState) and initialization (EntityState.Start()) are kept as separate
        // phases: every state a controller will ever have is registered first, and only once
        // RegisterStates() has fully returned do any of their Start() methods run. This means a
        // state's Start() can safely assume every sibling state on this controller already
        // exists, rather than only the ones registered before it.
        private readonly List<EntityState> _registeredStates = new List<EntityState>();
        private string _initialStateKey;

        /// <summary>
        /// Optional extension point for registering states in code, in addition to (or instead
        /// of) the editor-configured list above. Runs after the editor-configured states, so a
        /// state added here with isDefault: true takes precedence over the inspector's default.
        /// </summary>
        protected virtual void RegisterStates() { }

        // The machine ticks in the States phase of the fixed tick. Without a session, or with no Entity (menus), it runs from Update.
        private TickHandle _tick;
        private Entity _tickEntity;
        private bool _started;
        private float _delta;
        private int _playedOnFrame = -1;

        /// <summary>Seconds of the entity's own time covered by the step now running. States time things with this, never Time.deltaTime.</summary>
        public float Delta {
            get { return _delta; }
        }

        /// <summary>True for a controller that ticks with the game (it has an Entity); a menu's controller runs every frame, even paused.</summary>
        protected virtual bool TicksWithGame {
            get {
                if (_tickEntity == null) { _tickEntity = GetComponent<Entity>(); }
                return _tickEntity != null;
            }
        }

        protected virtual void OnEnable() {
            if (_started) { RegisterTick(); }
        }

        protected virtual void OnDisable() {
            _tick.Unregister();
            _tick = default;
        }

        private void RegisterTick() {
            if (!isActiveAndEnabled || !Game.HasSession || !TicksWithGame) { return; }

            _tick.Unregister();
            EntityModel model = _tickEntity.EnsureModel();
            GameSession session = Game.Session;
            _tick = session.Ticks.Register(this, TickPhase.States, TickRate.EveryTick, model != null ? model.Id : default, session.Lifetime);
        }

        public void Tick(in TickInfo info) {
            Advance(info.Delta);
        }

        protected void Start() {
            RegisterSerializedStates();
            RegisterStates();
            RegisterGraphs();

            foreach (EntityState state in _registeredStates) {
                state.Start();
            }

            if (_initialStateKey != null) {
                _stateMachine.SetState(_initialStateKey, true);
            }

            _started = true;
            RegisterTick();
        }

        private void RegisterGraphs() {
            foreach (StateGraphDefinition graph in _graphs) {
                if (graph != null) { AddGraph(graph); }
            }
        }

        /// <summary>
        /// Builds a state graph into this controller's machine: each of its states is added under its name, next to the code states, and
        /// <c>SetState(name)</c> works for both. If nothing else has chosen a start state, the graph's entry state is it.
        /// </summary>
        public StateGraphRuntime AddGraph(StateGraphDefinition graph) {
            if (graph == null) { throw new ArgumentNullException(nameof(graph)); }

            if (_graphHost == null) { _graphHost = new GraphHost(this); }
            StateGraphRuntime runtime = new StateGraphRuntime(graph, _graphHost);
            runtime.Build(_stateMachine);
            _graphRuntimes.Add(runtime);

            if (_initialStateKey == null && runtime.Entry != null) {
                _initialStateKey = runtime.Entry.Node.Name;
            }

            return runtime;
        }

        /// <summary>The graphs built into this controller, in the order they were added.</summary>
        public IReadOnlyList<StateGraphRuntime> Graphs {
            get { return _graphRuntimes; }
        }

        // What a graph reads from the controller: the entity's model and intent, the animation flags and the animator.
        private sealed class GraphHost : IStateGraphHost {

            private readonly StateController _controller;
            private Entity _entity;
            private IntentSource _intent;

            public GraphHost(StateController controller) { _controller = controller; }

            public EntityModel Model {
                get {
                    if (_entity == null) { _entity = _controller.GetComponent<Entity>(); }
                    return _entity != null ? _entity.Model : null;
                }
            }

            public Intent Intent {
                get {
                    if (_intent == null) { _intent = _controller.GetComponent<IntentSource>(); }
                    return _intent != null ? _intent.Current : null;
                }
            }

            public float DeltaTime {
                get { return _controller.Delta; }
            }

            public bool GetEventFlag(string name) { return _controller.GetEventBoolean(name); }

            public void SetEventFlag(string name, bool value) { _controller.SetEventBoolean(name, value); }

            public void PlayAnimation(string state, int layer, float normalizedTime) { _controller.Play(state, layer, normalizedTime); }
        }

        private void RegisterSerializedStates() {
            foreach (EntityState state in _states) {
                if (state == null) { continue; }

                AddState(state, isDefault: state == _defaultState);
            }
        }

        /// <summary>
        ///
        /// </summary>
        protected void Update() {
            if (!_tick.IsRegistered) { Advance(Time.deltaTime); }
        }

        private void Advance(float delta) {
            EntityModel model = _tickEntity != null ? _tickEntity.Model : null;
            _delta = model != null ? delta * model.TimeScale : delta;

            // Runs before the state machine's own Update() so a state reading
            // GetEventBoolean(AnimationEndedEventName) this frame sees this frame's playback
            // progress, not last frame's — otherwise a state entered this same frame (via a
            // transition below) could immediately read "ended" left over from the clip it just
            // replaced.
            UpdateAnimationEndedEvent();

            _stateMachine.Update();

            if (_stateMachine.CurrentState != null) {
                _currentState = _stateMachine.CurrentState.ReferenceKey;
            }
        }

        /// <summary>
        /// Derives AnimationEndedEventName from the Animator's own playback progress instead of
        /// relying on a hand-placed Animation Event at the last frame of every clip — that
        /// placement is easy to get slightly wrong, or forget entirely, per clip. No-ops for a
        /// StateController that has never called Play() (see the comment on _animator below).
        /// </summary>
        private void UpdateAnimationEndedEvent() {
            if (_animator == null) { return; }

            // A clip started this frame is not playing yet (the animator evaluates after the fixed ticks and Update), so its
            // progress still reads as the clip it replaces. Several fixed ticks can run before that happens.
            if (Time.frameCount <= _playedOnFrame) { return; }

            AnimatorStateInfo stateInfo = _animator.GetCurrentAnimatorStateInfo(0);
            if (stateInfo.normalizedTime >= 1.0f && !_animator.IsInTransition(0)) {
                SetEventBooleanTrue(AnimationEndedEventName);
            }
        }

        /// <summary>
        /// Registers a state with this controller. The state's Start() is deferred until every
        /// state registered via RegisterStates() exists, and setState only takes effect (calling
        /// Enter() on the state machine) after all of those Start() calls have completed.
        /// </summary>
        /// <param name="key"></param>
        /// <param name="state"></param>
        /// <param name="setState"></param>
        public void AddState(string key, EntityState state, bool setState = false) {
            _stateMachine.AddState(key, state);
            state.SetStateController(this);
            _registeredStates.Add(state);

            if (setState) {
                _initialStateKey = key;
            }
        }

        /// <summary>
        /// Registers a state, deriving its key from its own type (see
        /// <see cref="EntityState.Key{T}"/>) instead of requiring a hand-written key constant.
        /// This is the preferred way to register a state — the string-keyed overload above still
        /// exists because the underlying StateMachine (bbunity-state-machines) is key-based, but
        /// callers should not need to think about keys directly.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="state"></param>
        /// <param name="isDefault"></param>
        public void AddState<T>(T state, bool isDefault = false) where T : EntityState {
            AddState(EntityState.KeyFor(state.GetType()), state, isDefault);
        }

        /// <summary>
        /// Forces an immediate transition to the state registered for type T. Unlike
        /// EntityState.SetState&lt;T&gt;() (called from within a state's own Update() to decide its
        /// own next state), this is for external triggers — e.g. a hit reaction that needs to
        /// interrupt whatever the current state's own Update() would otherwise have decided.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="forceTransition"></param>
        public void SetState<T>(bool forceTransition = true) where T : EntityState {
            _stateMachine.SetState(EntityState.KeyFor(typeof(T)), forceTransition);
        }

        /// <summary>
        /// Transitions to the given state instance, resolving its key from its runtime type. For
        /// callers that only have a runtime EntityState reference rather than a compile-time
        /// type — e.g. a data-driven caller that resolves its target state from configuration —
        /// so SetState&lt;T&gt;() isn't callable. Defaults forceTransition to false (unlike
        /// SetState&lt;T&gt;()): a data-driven caller may re-evaluate and re-target the same state
        /// every frame, and that should be a no-op rather than repeatedly re-entering it.
        /// </summary>
        /// <param name="targetState"></param>
        /// <param name="forceTransition"></param>
        public void SetState(EntityState targetState, bool forceTransition = false) {
            _stateMachine.SetState(EntityState.KeyFor(targetState.GetType()), forceTransition);
        }

        /*
         * Animation Event Functionality
         *
         * States poll these via EntityState (e.g. BaseState in the game layer) to query
         * animation-driven flags and play clips — animation-driven transitions are a state
         * machine concept, so this lives here rather than on the shared EntityController base.
         */

        public void SetEventBooleanTrue(string eventName) {
            _animationEvents[eventName] = true;
        }

        public void SetEventBooleanFalse(string eventName) {
            _animationEvents[eventName] = false;
        }

        public void SetEventBoolean(string eventName, bool booleanValue) {
            _animationEvents[eventName] = booleanValue;
        }

        public bool GetEventBoolean(string eventName) {
            _animationEvents.TryGetValue(eventName, out bool value);

            return value;
        }

        /// <summary>
        /// Utility method for calling 'Play' on the animator instance
        /// </summary>
        /// <param name="stateName"></param>
        /// <param name="layer"></param>
        /// <param name="normalizedTime"></param>
        public void Play(string stateName, int layer = -1, float normalizedTime = 0.0f) {
            GetAnimator().Play(stateName, layer, normalizedTime);
            _playedOnFrame = Time.frameCount;
        }

        private Animator GetAnimator() {
            if (_animator == null) {
                // GetComponentInChildren, not GetComponent: the Animator lives wherever the
                // visuals do, which for a sprite-based entity is a child (see Entity2D's "Visual"
                // building block) rather than the root StateController sits on. Still finds one
                // on the root itself first if present, so this doesn't regress anything that
                // already had the Animator directly alongside its StateController.
                _animator = GetComponentInChildren<Animator>();
                if (_animator == null) { throw new InvalidAnimatorException(); }
            }

            return _animator;
        }
    }
}