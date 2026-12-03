using System;
using System.Collections.Generic;
using BBUnity.Identity;
using BBUnity.Magnitudes;

namespace BBUnity.Statistics {

    /// <summary>
    /// The run-time number built from a <see cref="ValueStatisticDefinition"/>: a base value plus modifiers. The final value is
    /// the base with flat modifiers added, scaled by the summed percent modifiers, replaced by an override if one applies,
    /// clamped to the range, and rounded once. It is recomputed when a modifier or the base changes and then read at no cost.
    /// </summary>
    public sealed class ValueStatistic {

        private sealed class Active {
            public StatisticModifier Modifier;
            public float Remaining;
        }

        private readonly List<Active> _modifiers = new List<Active>();
        private float _base;
        private float _value;
        private float _minimum = float.NegativeInfinity;
        private float _maximum = float.PositiveInfinity;

        public ValueStatistic(ValueStatisticDefinition definition, float baseValue)
            : this((StatisticDefinition)definition, baseValue) { }

        // The maximum of a resource is a value statistic too, with the resource's definition.
        internal ValueStatistic(StatisticDefinition definition, float baseValue) {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            var clamp = definition.Get<Clamped>();
            if (clamp != null) {
                _minimum = clamp.Minimum;
                _maximum = clamp.Maximum;
            }
            _base = baseValue;
            _value = Compute();
        }

        public StatisticDefinition Definition { get; }

        /// <summary>The final value, as of the last change.</summary>
        public float Value => _value;

        public float Base {
            get { return _base; }
            set {
                if (_base == value) return;
                _base = value;
                Refresh();
            }
        }

        public int ModifierCount => _modifiers.Count;

        /// <summary>Raised with the previous and new final value when it changes.</summary>
        public event Action<ValueStatistic, float, float> Changed;

        // Raised when a modifier with a duration is added, so the entity knows it must tick.
        internal event Action TimedModifierAdded;

        /// <summary>Narrows the range (a set's per-entry range) beyond the definition's. Use before any modifier is added.</summary>
        public void SetRange(float minimum, float maximum) {
            _minimum = minimum;
            _maximum = maximum;
            Refresh();
        }

        /// <summary>Adds a modifier, applying its stacking rule against modifiers from the same source and operation. Returns false if the rule dropped it.</summary>
        public bool AddModifier(in StatisticModifier modifier) {
            switch (modifier.Stacking) {
                case StackingRule.ReplaceSameSource:
                    RemoveWhere(modifier.Source, modifier.Operation);
                    break;
                case StackingRule.HighestWins: {
                    var existing = Find(modifier.Source, modifier.Operation);
                    if (existing != null) {
                        if (Math.Abs(modifier.Value) <= Math.Abs(existing.Modifier.Value)) return false;
                        RemoveWhere(modifier.Source, modifier.Operation);
                    }
                    break;
                }
                case StackingRule.RefreshDuration: {
                    var existing = Find(modifier.Source, modifier.Operation);
                    if (existing != null) {
                        existing.Remaining = modifier.Duration;
                        if (modifier.Duration > 0f) TimedModifierAdded?.Invoke();
                        return false;
                    }
                    break;
                }
            }

            _modifiers.Add(new Active { Modifier = modifier, Remaining = modifier.Duration });
            Refresh();
            if (modifier.Duration > 0f) TimedModifierAdded?.Invoke();
            return true;
        }

        /// <summary>Removes every modifier this source applied. Returns how many.</summary>
        public int RemoveModifiers(UniqueId source) {
            var removed = _modifiers.RemoveAll(active => active.Modifier.Source == source);
            if (removed > 0) Refresh();
            return removed;
        }

        /// <summary>Sets the stack count of every magnitude-based modifier from this source and resolves them again.</summary>
        public void SetStacks(UniqueId source, int stacks, in MagnitudeContext context) {
            var changed = false;
            for (var i = 0; i < _modifiers.Count; i++) {
                var active = _modifiers[i];
                if (active.Modifier.Source != source || active.Modifier.Magnitude == null) continue;
                var updated = new MagnitudeContext(context.Attacker, context.Entity, stacks);
                active.Modifier = active.Modifier.WithValue(active.Modifier.Magnitude.ResolveFloat(updated), stacks);
                changed = true;
            }
            if (changed) Refresh();
        }

        /// <summary>Resolves every magnitude-based modifier again (a tag it counts came or went). Returns true if one exists.</summary>
        public bool ReResolve(in MagnitudeContext context) {
            var any = false;
            for (var i = 0; i < _modifiers.Count; i++) {
                var active = _modifiers[i];
                if (active.Modifier.Magnitude == null) continue;
                var resolved = new MagnitudeContext(context.Attacker, context.Entity, active.Modifier.Stacks);
                active.Modifier = active.Modifier.WithValue(active.Modifier.Magnitude.ResolveFloat(resolved), active.Modifier.Stacks);
                any = true;
            }
            if (any) Refresh();
            return any;
        }

        /// <summary>True if any modifier takes its amount from a magnitude.</summary>
        public bool HasMagnitudeModifiers {
            get {
                for (var i = 0; i < _modifiers.Count; i++) {
                    if (_modifiers[i].Modifier.Magnitude != null) return true;
                }
                return false;
            }
        }

        /// <summary>True if any modifier has a duration and so needs the entity to tick.</summary>
        public bool HasTimedModifiers {
            get {
                for (var i = 0; i < _modifiers.Count; i++) {
                    if (_modifiers[i].Modifier.Duration > 0f) return true;
                }
                return false;
            }
        }

        /// <summary>Counts down timed modifiers by game time and removes the ones that ran out.</summary>
        public void Tick(float deltaTime) {
            var expired = false;
            for (var i = _modifiers.Count - 1; i >= 0; i--) {
                var active = _modifiers[i];
                if (active.Modifier.Duration <= 0f) continue;
                active.Remaining -= deltaTime;
                if (active.Remaining > 0f) continue;
                _modifiers.RemoveAt(i);
                expired = true;
            }
            if (expired) Refresh();
        }

        /// <summary>Copies the modifiers into the list (oldest first), for an inspector or a debugger.</summary>
        public void CopyModifiersTo(List<StatisticModifier> result) {
            for (var i = 0; i < _modifiers.Count; i++) result.Add(_modifiers[i].Modifier);
        }

        private Active Find(UniqueId source, ModifierOperation operation) {
            for (var i = 0; i < _modifiers.Count; i++) {
                if (_modifiers[i].Modifier.Source == source && _modifiers[i].Modifier.Operation == operation) return _modifiers[i];
            }
            return null;
        }

        private void RemoveWhere(UniqueId source, ModifierOperation operation) {
            _modifiers.RemoveAll(active => active.Modifier.Source == source && active.Modifier.Operation == operation);
        }

        private float Compute() {
            var flat = 0f;
            var percent = 0f;
            var hasOverride = false;
            var overrideValue = 0f;
            for (var i = 0; i < _modifiers.Count; i++) {
                var modifier = _modifiers[i].Modifier;
                switch (modifier.Operation) {
                    case ModifierOperation.Flat: flat += modifier.Value; break;
                    case ModifierOperation.Percent: percent += modifier.Value; break;
                    default: hasOverride = true; overrideValue = modifier.Value; break;
                }
            }

            var result = hasOverride ? overrideValue : (_base + flat) * (1f + percent / 100f);
            if (result < _minimum) result = _minimum;
            if (result > _maximum) result = _maximum;
            // Rounded once, on the final value, and the range is exact so rounding cannot push it out.
            result = Definition.Round(result);
            if (result < _minimum) result = _minimum;
            if (result > _maximum) result = _maximum;
            return result;
        }

        private void Refresh() {
            var previous = _value;
            _value = Compute();
            if (_value != previous) Changed?.Invoke(this, previous, _value);
        }
    }
}
