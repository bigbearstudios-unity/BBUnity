using System;
using System.Collections.Generic;
using BBUnity.Conditions;
using BBUnity.Entities;
using BBUnity.Events;
using BBUnity.Identity;
using BBUnity.Statistics;
using BBUnity.Tags;

namespace BBUnity.StatusEffects {

    /// <summary>What an application may change about the effect: a spell scaled by the caster's power, or a longer duration.</summary>
    public readonly struct StatusEffectOverrides {

        public StatusEffectOverrides(float? durationSeconds = null, float magnitudeScale = 1f) {
            DurationSeconds = durationSeconds;
            MagnitudeScale = magnitudeScale;
        }

        /// <summary>A duration to use instead of the definition's, or null.</summary>
        public float? DurationSeconds { get; }

        /// <summary>Multiplies how strong the effect is (1 is full strength; 0 is treated as 1 so a default struct changes nothing).</summary>
        public float MagnitudeScale { get; }
    }

    /// <summary>
    /// An entity's active status effects and the rules for applying, stacking and removing them, as plain C# with no scene (the
    /// <c>StatusEffectState</c> of its <see cref="EntityModel"/>). Everything an effect does is registered under the application's
    /// own id, so removing it, however it ends, is one cleanup: <c>Statistics.RemoveAll(source)</c> and <c>Tags.RemoveAll(source)</c>.
    /// <para>
    /// Applying runs a fixed pipeline: blocked by the entity's tags, then the chance roll, the duration and magnitude scales (from
    /// <see cref="ResistsStatusEffect"/> statistics), then stacking. It ticks through the <see cref="TickService"/> only while
    /// effects are active, on its <see cref="IEffectClock"/>.
    /// </para>
    /// </summary>
    public sealed class StatusEffectState {

        private const int MaximumPeriodicSteps = 100;

        private sealed class TickAdapter : ITickable {

            private readonly StatusEffectState _state;

            public TickAdapter(StatusEffectState state) { _state = state; }

            public void Tick(in TickInfo info) {
                _state.Tick(_state.Clock.DeltaFor(_state._entity, info.Delta));
            }
        }

        private readonly EntityModel _entity;
        private readonly EventBus _events;
        private readonly RandomService _random;
        private readonly List<StatusEffectInstance> _active = new List<StatusEffectInstance>();
        private readonly List<StatusEffectInstance> _scratch = new List<StatusEffectInstance>();
        private readonly ConditionContext _conditionContext;
        private TickHandle _tickHandle;
        private int _applications;
        private ulong _instanceCounter;

        /// <param name="events">The game bus, or null to publish nothing.</param>
        /// <param name="random">The session's random service for the resistance roll, or null: a chance resistance then blocks only at 100%.</param>
        public StatusEffectState(EntityModel entity, EventBus events = null, RandomService random = null) {
            _entity = entity ?? throw new ArgumentNullException(nameof(entity));
            _events = events;
            _random = random;
            _conditionContext = new ConditionContext { Self = entity, Events = events, Random = random };
        }

        /// <summary>What durations and periodic intervals count on. Game time unless a turn pack sets its own.</summary>
        public IEffectClock Clock { get; set; } = GameTimeEffectClock.Instance;

        public IReadOnlyList<StatusEffectInstance> Active => _active;

        public event Action<StatusEffectInstance> Applied;

        public event Action<StatusEffectInstance> Removed;

        public event Action<StatusEffectInstance> StacksChanged;

        /// <summary>Registers the state's one tick under the entity's lifetime. It runs only while an effect is active.</summary>
        public void BindTicks(TickService ticks, Lifetime lifetime) {
            if (ticks == null) throw new ArgumentNullException(nameof(ticks));
            _tickHandle.Unregister();
            _tickHandle = ticks.Register(new TickAdapter(this), TickPhase.Late, _active.Count > 0 ? TickRate.EveryTick : TickRate.Asleep, _entity.Id, lifetime);
        }

        // ---- lookup ----

        public bool Has(StatusEffectDefinition definition) {
            return Find(definition) != null;
        }

        /// <summary>The first active application of the definition, or null.</summary>
        public StatusEffectInstance Find(StatusEffectDefinition definition) {
            for (var i = 0; i < _active.Count; i++) {
                if (_active[i].Definition == definition) return _active[i];
            }
            return null;
        }

        // ---- applying ----

        /// <summary>
        /// Applies an effect. Returns the instance that now carries it (a new one, or the one a refresh or stack changed), or null if it
        /// was blocked, resisted or ignored.
        /// </summary>
        public StatusEffectInstance Apply(StatusEffectDefinition definition, UniqueId applier = default, StatusEffectOverrides overrides = default) {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (_entity.Lifetime.IsEnded) return null;
            var settings = definition.Settings;

            if (_entity.Tags.Matches(settings.BlockedBy) && !settings.BlockedBy.IsEmpty) return null;

            float chanceResist, durationResist, magnitudeResist;
            ReadResistance(settings, out chanceResist, out durationResist, out magnitudeResist);
            if (chanceResist > 0f && !Lands(definition, chanceResist)) {
                if (_events != null) _events.Publish(new StatusEffectResisted(_entity.Id, definition, applier));
                return null;
            }

            var duration = overrides.DurationSeconds ?? settings.Duration;
            duration *= 1f - durationResist;
            var scale = (overrides.MagnitudeScale > 0f ? overrides.MagnitudeScale : 1f) * (1f - magnitudeResist);

            var existing = FindStackTarget(definition, settings, applier);
            if (existing != null) {
                switch (settings.Stacking) {
                    case StatusStacking.Ignore:
                        return null;
                    case StatusStacking.Refresh:
                        Refresh(existing, duration);
                        return existing;
                    case StatusStacking.Intensity:
                        Refresh(existing, duration);
                        if (existing.Stacks < settings.MaxStacks) {
                            existing.Stacks++;
                            for (var i = 0; i < existing.Parts.Length; i++) existing.Parts[i].OnStacksChanged(existing.Stacks);
                            StacksChanged?.Invoke(existing);
                        }
                        return existing;
                    case StatusStacking.Replace:
                        Remove(existing);
                        break;
                }
            }
            return Begin(definition, settings, applier, duration, scale);
        }

        private StatusEffectInstance FindStackTarget(StatusEffectDefinition definition, StatusEffectSettings settings, UniqueId applier) {
            if (settings.Stacking == StatusStacking.Independent) return null;
            for (var i = 0; i < _active.Count; i++) {
                var candidate = _active[i];
                if (candidate.Definition != definition) continue;
                if (settings.StackScope == StatusStackScope.PerApplier && candidate.Applier != applier) continue;
                return candidate;
            }
            return null;
        }

        private static void Refresh(StatusEffectInstance instance, float duration) {
            if (instance.HasTimer) instance.Remaining = duration > 0f ? duration : instance.Duration;
            instance.Charges = instance.Settings.Charges;
        }

        private StatusEffectInstance Begin(StatusEffectDefinition definition, StatusEffectSettings settings, UniqueId applier, float duration, float scale) {
            var id = UniqueId.RuntimeOnly(StableHash.Combine(_entity.Id.Hash, ++_instanceCounter));
            var instance = new StatusEffectInstance(id, definition, settings, applier, duration, scale);

            var granted = settings.GrantedTags.Tags;
            for (var i = 0; i < granted.Count; i++) {
                if (granted[i] != null) _entity.Tags.Add(granted[i], id);
            }

            var context = new StatusEffectContext(_entity, instance);
            var parts = definition.Parts;
            var instances = new StatusEffectPartInstance[parts.Count];
            for (var i = 0; i < parts.Count; i++) instances[i] = parts[i].CreateInstance(context);
            instance.Parts = instances;

            _active.Add(instance);
            WakeTick();
            for (var i = 0; i < instances.Length; i++) instances[i].OnApplied();

            Applied?.Invoke(instance);
            if (_events != null) _events.Publish(new StatusEffectApplied(_entity.Id, definition, applier));
            return instance;
        }

        // ---- resistance ----

        // The reductions, 0 to 1, from every ResistsStatusEffect statistic whose tag the effect carries (or sits under).
        private void ReadResistance(StatusEffectSettings settings, out float chance, out float duration, out float magnitude) {
            chance = duration = magnitude = 0f;
            var effectTags = settings.EffectTags.Tags;
            if (effectTags.Count == 0) return;

            foreach (var statistic in _entity.Statistics.Values) {
                var resists = statistic.Definition.Get<ResistsStatusEffect>();
                if (resists == null || resists.EffectTag == null || !TagQuery.Has(effectTags, resists.EffectTag)) continue;
                var fraction = Clamp01(statistic.Value / 100f);
                if ((resists.Reduces & StatusResistanceEffects.Chance) != 0) chance = Combine(chance, fraction);
                if ((resists.Reduces & StatusResistanceEffects.Duration) != 0) duration = Combine(duration, fraction);
                if ((resists.Reduces & StatusResistanceEffects.Magnitude) != 0) magnitude = Combine(magnitude, fraction);
            }
        }

        // Two resistances multiply what gets through, so they never exceed 100% together.
        private static float Combine(float existing, float added) { return 1f - (1f - existing) * (1f - added); }

        private static float Clamp01(float value) { return value < 0f ? 0f : (value > 1f ? 1f : value); }

        private bool Lands(StatusEffectDefinition definition, float resisted) {
            if (resisted >= 1f) return false;
            if (_random == null) return true;
            var key = StableHash.Combine(_entity.Id.Hash, definition.Id.Hash);
            return _random.RollFloat(key, _applications++) >= resisted;
        }

        // ---- removing ----

        /// <summary>Ends an application: its parts are told, then everything it registered is removed under its id. Safe to call twice.</summary>
        public void Remove(StatusEffectInstance instance) {
            if (instance == null || instance.IsRemoved) return;
            instance.IsRemoved = true;
            _active.Remove(instance);

            for (var i = instance.Parts.Length - 1; i >= 0; i--) instance.Parts[i].OnRemoved();
            _entity.Statistics.RemoveAll(instance.Id);
            _entity.Tags.RemoveAll(instance.Id);

            Removed?.Invoke(instance);
            if (_events != null) _events.Publish(new StatusEffectRemoved(_entity.Id, instance.Definition, instance.Applier));
            SleepTickIfIdle();
        }

        /// <summary>
        /// Removes every active effect whose effect tags satisfy the query (a cleanse: <c>Poison</c>, or <c>Debuff</c> and not
        /// <c>Boss</c>). Returns how many ended.
        /// </summary>
        public int RemoveWhere(TagQuery query) {
            _scratch.Clear();
            for (var i = 0; i < _active.Count; i++) {
                if (query.Matches(_active[i].Settings.EffectTags.Tags)) _scratch.Add(_active[i]);
            }
            var count = _scratch.Count;
            for (var i = 0; i < count; i++) Remove(_scratch[i]);
            _scratch.Clear();
            return count;
        }

        /// <summary>Removes every active effect (the entity died, or a fresh start).</summary>
        public void RemoveAll() {
            while (_active.Count > 0) Remove(_active[_active.Count - 1]);
        }

        /// <summary>Uses one charge of the effect (a hit taken); it ends when none are left. Does nothing for an effect with no charges.</summary>
        public void ConsumeCharge(StatusEffectInstance instance) {
            if (instance == null || instance.IsRemoved || instance.Settings.Charges <= 0) return;
            if (--instance.Charges <= 0) Remove(instance);
        }

        /// <summary>Ends everything without ceremony, for an entity that is being destroyed.</summary>
        public void Clear() {
            RemoveAll();
            _tickHandle.Unregister();
            _tickHandle = default;
        }

        // ---- ticking ----

        /// <summary>Advances every effect by <paramref name="delta"/> clock units: timers, parts and "ends when" conditions.</summary>
        public void Tick(float delta) {
            if (delta <= 0f || _active.Count == 0) return;
            _scratch.Clear();
            _scratch.AddRange(_active);
            for (var i = 0; i < _scratch.Count; i++) {
                var instance = _scratch[i];
                if (instance.IsRemoved) continue;

                for (var p = 0; p < instance.Parts.Length; p++) instance.Parts[p].OnTick(delta);
                if (instance.IsRemoved) continue;

                if (instance.HasTimer) {
                    instance.Remaining -= delta;
                    if (instance.Remaining <= 0f) { Remove(instance); continue; }
                }
                var endsWhen = instance.Settings.EndsWhen;
                if (endsWhen != null) {
                    _conditionContext.Counterparty = instance;
                    if (endsWhen.Evaluate(_conditionContext).Passed) Remove(instance);
                }
            }
            _scratch.Clear();
        }

        private void WakeTick() {
            if (_tickHandle.IsRegistered && _tickHandle.Rate.Every != TickRate.EveryTick.Every) _tickHandle.SetRate(TickRate.EveryTick);
        }

        private void SleepTickIfIdle() {
            if (_active.Count == 0 && _tickHandle.IsRegistered && !_tickHandle.Rate.IsAsleep) _tickHandle.SetRate(TickRate.Asleep);
        }
    }
}
