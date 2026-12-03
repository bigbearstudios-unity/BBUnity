using BBUnity.Entities;
using BBUnity.StatusEffects;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Input {

    /// <summary>
    /// Something that supplies an entity's <see cref="Intent"/>: the player's input, an AI brain, a cutscene's script, a replay or a test. The
    /// body (states, movement, combat) reads <c>Intent</c> and does not care which. Each fixed tick, in <see cref="LatchPhase"/>, the source's
    /// <see cref="Sample"/> runs (for a source that has to produce its intent at that moment, such as a replay or a brain), then the intent latches,
    /// so everything written since the last tick becomes readable at once and a press that came and went between two ticks is not lost.
    /// <para>
    /// A source with no <see cref="Entity"/> still works: it ticks on an entity-less registration, and a test can call <see cref="LatchNow"/> directly.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(5)]
    public abstract class IntentSource : EntityController, ITickable {

        private readonly Intent _intent = new Intent();
        private TickHandle _tick;
        private Entity _entity;

        /// <summary>This tick's intent. Read it from states and movement; sources write it through their own methods.</summary>
        public Intent Current => _intent;

        /// <summary>Which tick phase latches the intent. Player input latches first; an AI brain latches in its own phase, after it has decided.</summary>
        protected virtual TickPhase LatchPhase => TickPhase.InputLatch;

        /// <summary>The intent tag this source produces for a name (the tag asset's name), or null. Game code that names its intents in constants asks here.</summary>
        public virtual TagDefinition TagNamed(string tagName) { return null; }

        /// <summary>Called each tick just before the latch, to write the intent now. A player source writes from input callbacks instead and leaves this empty.</summary>
        protected virtual void Sample(Intent intent) { }

        /// <summary>Samples and latches now, counting a buffer down by <paramref name="delta"/>. The tick calls it; a test or a replay driver can too.</summary>
        public void LatchNow(float delta) {
            Sample(_intent);
            _intent.Latch(delta);
        }

        public void Tick(in TickInfo info) {
            var entity = EntityComponent;
            var model = entity != null ? entity.Model : null;
            LatchNow(GameTimeEffectClock.Instance.DeltaFor(model, info.Delta));
        }

        protected Entity EntityComponent {
            get {
                if (_entity == null) _entity = GetComponent<Entity>();
                return _entity;
            }
        }

        protected virtual void OnEnable() {
            Register();
        }

        protected virtual void Start() {
            if (!_tick.IsRegistered) Register();
        }

        protected virtual void OnDisable() {
            _tick.Unregister();
            _tick = default;
            _intent.Clear();
        }

        private void Register() {
            if (!isActiveAndEnabled || !Game.HasSession) return;
            _tick.Unregister();
            var entity = EntityComponent;
            var model = entity != null ? entity.EnsureModel() : null;
            var session = Game.Session;
            _tick = session.Ticks.Register(this, LatchPhase, TickRate.EveryTick, model != null ? model.Id : default, session.Lifetime);
        }
    }
}
