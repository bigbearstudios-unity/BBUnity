using BBUnity.Identity;

namespace BBUnity.Statistics {

    public sealed partial class StatisticState {

        private sealed class TickAdapter : ITickable {

            private readonly StatisticState _state;

            public TickAdapter(StatisticState state) { _state = state; }

            public void Tick(in TickInfo info) {
                // The tick's delta is the global one for the ticks it covers; the entity's own time scale (hit stop, slow motion) applies on top.
                var scale = _state._time != null ? _state._time.TimeScale : 1f;
                _state.Tick(info.Delta * scale);
                _state.RefreshTickRate();
            }
        }

        private TickHandle _tickHandle;
        private ITimeScaled _time;
        private bool _staticTick;

        /// <summary>True if something needs game time: effectors, a window on a threshold, or a modifier with a duration.</summary>
        public bool NeedsTick {
            get {
                if (_staticTick) return true;
                foreach (var statistic in _values) {
                    if (statistic.HasTimedModifiers) return true;
                }
                foreach (var resource in _resources) {
                    if (resource.Maximum.HasTimedModifiers || resource.HasEffectors) return true;
                }
                return false;
            }
        }

        /// <summary>
        /// Registers the statistics' one tick with the service under the entity's lifetime. It runs only while something needs it
        /// (an effector, a threshold window, a timed modifier) and sleeps otherwise, at no cost. The delta is the game's, scaled by
        /// <paramref name="time"/> (the entity's own time scale).
        /// </summary>
        public void BindTicks(TickService ticks, Lifetime lifetime, ITimeScaled time) {
            if (ticks == null) throw new System.ArgumentNullException(nameof(ticks));
            _time = time;
            _tickHandle.Unregister();
            _tickHandle = ticks.Register(new TickAdapter(this), TickPhase.Late, NeedsTick ? TickRate.EveryTick : TickRate.Asleep, _owner, lifetime);
        }

        /// <summary>
        /// Adds an effector that is not part of the definition to the entity's resource (a status effect's regeneration or drain),
        /// owned by <paramref name="source"/> so <see cref="RemoveEffectors"/> takes it back, and wakes the tick. Returns false if the
        /// entity has no such resource.
        /// </summary>
        public bool AddEffector(ResourceStatisticDefinition definition, ResourceEffector effector, UniqueId source) {
            if (effector == null) throw new System.ArgumentNullException(nameof(effector));
            ResourceStatistic resource;
            if (!TryGet(definition, out resource)) return false;
            resource.AddEffector(effector, source);
            RefreshTickRate();
            return true;
        }

        /// <summary>Removes every effector this source added, from every resource. Returns how many.</summary>
        public int RemoveEffectors(UniqueId source) {
            var removed = 0;
            foreach (var resource in _resources) removed += resource.RemoveEffectors(source);
            if (removed > 0) RefreshTickRate();
            return removed;
        }

        /// <summary>Advances every statistic by game time: counts down timed modifiers, runs effectors and closes threshold windows.</summary>
        public void Tick(float deltaTime) {
            if (deltaTime <= 0f) return;
            foreach (var statistic in _values) statistic.Tick(deltaTime);
            foreach (var resource in _resources) {
                resource.Maximum.Tick(deltaTime);
                resource.Tick(deltaTime);
            }
            if (_thresholdBindings.Count > 0) {
                foreach (var resource in _resources) EvaluateThresholds(resource, default, false, deltaTime);
            }
        }

        private void RefreshTickRate() {
            if (!_tickHandle.IsRegistered) return;
            var wanted = NeedsTick ? TickRate.EveryTick : TickRate.Asleep;
            if (_tickHandle.Rate.Every != wanted.Every) _tickHandle.SetRate(wanted);
        }

        private void ClearTicking() {
            _tickHandle.Unregister();
            _tickHandle = default;
        }
    }
}
