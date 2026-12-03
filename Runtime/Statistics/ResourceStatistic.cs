using System;
using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Identity;

namespace BBUnity.Statistics {

    /// <summary>
    /// The run-time resource built from a <see cref="ResourceStatisticDefinition"/>: a current value between a minimum and a
    /// maximum, where the maximum is a <see cref="ValueStatistic"/> (so a modifier can raise or lower it). Every change says
    /// why it happened and who caused it, so thresholds, the regeneration delay and kill credit can use it. It stays inside its
    /// range, and what it does when the maximum moves is the definition's setting.
    /// </summary>
    public sealed class ResourceStatistic {

        private readonly float _minimum;
        private readonly List<(UniqueId Source, ResourceEffectorInstance Instance)> _effectors = new List<(UniqueId, ResourceEffectorInstance)>();
        private float _current;
        private float _secondsSinceReduction = float.PositiveInfinity;

        /// <param name="itemOverrides">Items of the definition's behaviors (an effector, a threshold, a part of one) replaced for this entity, by id. Null for none.</param>
        public ResourceStatistic(ResourceStatisticDefinition definition, float? minimum = null, float? baseMaximum = null, IReadOnlyList<LayerItem> itemOverrides = null) {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            ItemOverrides = itemOverrides;
            _minimum = minimum ?? definition.Minimum;
            Maximum = new ValueStatistic(definition, baseMaximum ?? definition.BaseMaximum);
            Maximum.Changed += OnMaximumChanged;
            Reset();

            var regenerating = definition.Get<Regenerating>();
            if (regenerating != null) {
                foreach (var effector in regenerating.EffectorsWith(itemOverrides)) {
                    if (effector != null) _effectors.Add((default, effector.CreateInstance(this)));
                }
            }
        }

        public ResourceStatisticDefinition Definition { get; }

        /// <summary>The items of the definition's behaviors this entity replaces, by id (from its statistic set's entry), or null.</summary>
        public IReadOnlyList<LayerItem> ItemOverrides { get; }

        /// <summary>The maximum, a value statistic: add modifiers to this to raise or lower it.</summary>
        public ValueStatistic Maximum { get; }

        public float Minimum => _minimum;

        public float Current => _current;

        /// <summary>Where the current value sits in its range, 0 at the minimum and 1 at the maximum.</summary>
        public float Fraction {
            get {
                var span = Maximum.Value - _minimum;
                return span <= 0f ? 0f : (_current - _minimum) / span;
            }
        }

        public bool IsAtMinimum => _current <= _minimum;

        public bool IsAtMaximum => _current >= Maximum.Value;

        /// <summary>
        /// Seconds of game time since the value was last reduced by damage or spending (an effector's own drain does not count),
        /// for a regeneration delay. Infinite before the first reduction.
        /// </summary>
        public float SecondsSinceReduction => _secondsSinceReduction;

        /// <summary>True if the definition has effectors (regeneration, drain, refill), which need a tick.</summary>
        public bool HasEffectors => _effectors.Count > 0;

        /// <summary>
        /// Adds an effector that is not part of the definition (a status effect's regeneration or drain), with the source that put it
        /// there so <see cref="RemoveEffectors"/> takes it back. The entity's tick must be awake for it to run; use
        /// <see cref="StatisticState.AddEffector"/>, which does that.
        /// </summary>
        internal void AddEffector(ResourceEffector effector, UniqueId source) {
            _effectors.Add((source, effector.CreateInstance(this)));
        }

        /// <summary>Removes every effector this source added. Returns how many.</summary>
        internal int RemoveEffectors(UniqueId source) {
            return _effectors.RemoveAll(entry => entry.Source == source);
        }

        /// <summary>Raised after the current value changes.</summary>
        public event Action<ResourceStatistic, StatisticChange> Changed;

        /// <summary>Adds <paramref name="amount"/> (negative to take away), keeping the value in range. Returns the amount that actually changed.</summary>
        public float Change(float amount, StatisticChangeKind kind, UniqueId source = default, object cause = null) {
            return MoveTo(_current + amount, kind, source, cause);
        }

        /// <summary>Takes damage: shorthand for a negative change of kind <see cref="StatisticChangeKind.Damage"/>.</summary>
        public float Damage(float amount, UniqueId source = default, object cause = null) {
            return Change(-Math.Abs(amount), StatisticChangeKind.Damage, source, cause);
        }

        public float Restore(float amount, UniqueId source = default, object cause = null) {
            return Change(Math.Abs(amount), StatisticChangeKind.Restore, source, cause);
        }

        /// <summary>Sets the current value (within the range). Returns the amount that changed.</summary>
        public float Set(float value, UniqueId source = default, object cause = null) {
            return MoveTo(value, StatisticChangeKind.Set, source, cause);
        }

        /// <summary>Puts the current value where the definition's reset behaviour says.</summary>
        public void Reset() {
            float target;
            switch (Definition.OnReset) {
                case ResetBehavior.ToMinimum: target = _minimum; break;
                case ResetBehavior.ToZero: target = 0f; break;
                default: target = Maximum.Value; break;
            }
            var previous = _current;
            _current = Clamp(target);
            if (_current != previous) Changed?.Invoke(this, new StatisticChange(Definition, previous, _current, StatisticChangeKind.Set, default));
        }

        /// <summary>Advances the time since the last reduction and runs the effectors, in game time.</summary>
        public void Tick(float deltaTime) {
            if (deltaTime <= 0f) return;
            _secondsSinceReduction += deltaTime;
            for (var i = 0; i < _effectors.Count; i++) _effectors[i].Instance.Tick(deltaTime);
        }

        private float MoveTo(float target, StatisticChangeKind kind, UniqueId source, object cause) {
            var previous = _current;
            _current = Clamp(target);
            var delta = _current - previous;
            if (delta < 0f && (kind == StatisticChangeKind.Damage || kind == StatisticChangeKind.Spend)) _secondsSinceReduction = 0f;
            if (delta != 0f) Changed?.Invoke(this, new StatisticChange(Definition, previous, _current, kind, source, cause));
            return delta;
        }

        private float Clamp(float value) {
            var maximum = Maximum.Value;
            // Rounded once, then held exactly inside the range.
            value = Definition.Round(value);
            if (value > maximum) value = maximum;
            if (value < _minimum) value = _minimum;
            return value;
        }

        private void OnMaximumChanged(ValueStatistic maximum, float previousMaximum, float newMaximum) {
            var previous = _current;
            switch (Definition.OnMaximumChange) {
                case MaximumChangeBehavior.KeepFraction: {
                    var oldSpan = previousMaximum - _minimum;
                    var fraction = oldSpan <= 0f ? 1f : (previous - _minimum) / oldSpan;
                    _current = Clamp(_minimum + fraction * (newMaximum - _minimum));
                    break;
                }
                case MaximumChangeBehavior.FillWithGain:
                    _current = Clamp(newMaximum > previousMaximum ? previous + (newMaximum - previousMaximum) : previous);
                    break;
                default:
                    _current = Clamp(previous);
                    break;
            }
            if (_current != previous) Changed?.Invoke(this, new StatisticChange(Definition, previous, _current, StatisticChangeKind.Effect, default));
        }
    }
}
