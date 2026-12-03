using System;
using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Events;
using BBUnity.Identity;
using BBUnity.Magnitudes;
using BBUnity.Tags;

namespace BBUnity.Statistics {

    /// <summary>
    /// The statistics of one entity (the <c>StatisticState</c> of its <see cref="Entities.EntityModel"/>), as plain C# with no
    /// scene, so a data-only entity has working statistics. It builds a <see cref="ValueStatistic"/> or
    /// <see cref="ResourceStatistic"/> from each definition and finds them by definition: <c>Get(definition)</c> returns the
    /// right type with no cast and fails with a clear message when the entity has none (use <see cref="TryGet(ValueStatisticDefinition, out ValueStatistic)"/>
    /// to ask). Lookup by name exists for designer-written formulas only.
    /// <para>
    /// A modifier can target one statistic or every statistic with a tag, and its source is a <see cref="UniqueId"/> so
    /// <see cref="RemoveAll"/> takes back everything one source applied. Every change raises <see cref="Changed"/> and, with a
    /// bus, <see cref="StatisticChanged"/>.
    /// </para>
    /// </summary>
    public sealed partial class StatisticState {

        private readonly UniqueId _owner;
        private readonly EventBus _events;
        private readonly List<ValueStatistic> _values = new List<ValueStatistic>();
        private readonly List<ResourceStatistic> _resources = new List<ResourceStatistic>();
        private readonly Dictionary<StatisticDefinition, object> _byDefinition = new Dictionary<StatisticDefinition, object>();
        private readonly List<(TagDefinition Tag, StatisticModifier Modifier)> _tagModifiers = new List<(TagDefinition, StatisticModifier)>();
        private readonly Dictionary<string, StatisticDefinition> _byName = new Dictionary<string, StatisticDefinition>();
        private MagnitudeContext _context;
        private bool _batching;

        /// <param name="owner">The entity's id, carried on the bus events.</param>
        /// <param name="events">The game bus, or null to publish nothing.</param>
        public StatisticState(UniqueId owner, EventBus events = null) {
            _owner = owner;
            _events = events;
        }

        /// <summary>Raised after any statistic of the entity changes: a resource's current value, or a value statistic's final value (and a resource's maximum).</summary>
        public event Action<StatisticChange> Changed;

        public int Count => _byDefinition.Count;

        public IReadOnlyList<ValueStatistic> Values => _values;

        public IReadOnlyList<ResourceStatistic> Resources => _resources;

        /// <summary>What a magnitude-based modifier reads when it resolves: the entity, for <c>PerTagCountMagnitude</c>. Set by the model.</summary>
        public void SetMagnitudeContext(in MagnitudeContext context) {
            _context = context;
        }

        // ---- building ----

        /// <summary>Adds a value statistic. A definition the entity already has is returned as it is.</summary>
        public ValueStatistic Add(ValueStatisticDefinition definition, float? baseValue = null, float? minimum = null, float? maximum = null) {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            object existing;
            if (_byDefinition.TryGetValue(definition, out existing)) return (ValueStatistic)existing;

            var statistic = new ValueStatistic(definition, baseValue ?? definition.BaseValue);
            if (minimum.HasValue || maximum.HasValue) statistic.SetRange(minimum ?? float.NegativeInfinity, maximum ?? float.PositiveInfinity);
            _values.Add(statistic);
            _byDefinition[definition] = statistic;
            statistic.Changed += OnValueChanged;
            statistic.TimedModifierAdded += RefreshTickRate;
            ApplyTagModifiers(statistic);
            RegisterName(definition);
            RegisterDerived(definition, statistic);
            AfterAdd();
            return statistic;
        }

        /// <summary>Adds a resource statistic and resets it to its starting value. A definition the entity already has is returned as it is.</summary>
        public ResourceStatistic Add(ResourceStatisticDefinition definition, float? minimum = null, float? baseMaximum = null, IReadOnlyList<LayerItem> itemOverrides = null) {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            object existing;
            if (_byDefinition.TryGetValue(definition, out existing)) return (ResourceStatistic)existing;

            var statistic = new ResourceStatistic(definition, minimum, baseMaximum, itemOverrides);
            _resources.Add(statistic);
            _byDefinition[definition] = statistic;
            statistic.Changed += OnResourceChanged;
            statistic.Maximum.Changed += OnValueChanged;
            statistic.Maximum.TimedModifierAdded += RefreshTickRate;
            ApplyTagModifiers(statistic.Maximum);
            RegisterName(definition);
            RegisterDerived(definition, statistic.Maximum);
            RegisterThresholds(statistic);
            AfterAdd();
            return statistic;
        }

        /// <summary>Adds every entry (the first for a definition wins). Entries with no definition are skipped.</summary>
        public void AddAll(IEnumerable<StatisticEntry> entries) {
            if (entries == null) return;
            _batching = true;
            try {
                AddEntries(entries);
            }
            finally {
                _batching = false;
            }
            AfterAdd();
        }

        private void AddEntries(IEnumerable<StatisticEntry> entries) {
            foreach (var entry in entries) {
                if (entry == null || entry.Definition == null) continue;
                var value = entry.Definition as ValueStatisticDefinition;
                if (value != null) {
                    Add(value, entry.OverridesBase ? entry.BaseValue : (float?)null,
                        entry.OverridesRange ? entry.Minimum : (float?)null, entry.OverridesRange ? entry.Maximum : (float?)null);
                    continue;
                }
                var resource = entry.Definition as ResourceStatisticDefinition;
                if (resource != null) Add(resource, entry.OverridesRange ? entry.Minimum : (float?)null, entry.OverridesRange ? entry.Maximum : (float?)null, entry.ItemOverrides);
            }
        }

        // ---- lookup ----

        public ValueStatistic Get(ValueStatisticDefinition definition) {
            ValueStatistic statistic;
            if (!TryGet(definition, out statistic)) throw Missing(definition);
            return statistic;
        }

        public ResourceStatistic Get(ResourceStatisticDefinition definition) {
            ResourceStatistic statistic;
            if (!TryGet(definition, out statistic)) throw Missing(definition);
            return statistic;
        }

        public bool TryGet(ValueStatisticDefinition definition, out ValueStatistic statistic) {
            object found;
            statistic = definition != null && _byDefinition.TryGetValue(definition, out found) ? found as ValueStatistic : null;
            return statistic != null;
        }

        public bool TryGet(ResourceStatisticDefinition definition, out ResourceStatistic statistic) {
            object found;
            statistic = definition != null && _byDefinition.TryGetValue(definition, out found) ? found as ResourceStatistic : null;
            return statistic != null;
        }

        public bool Has(StatisticDefinition definition) {
            return definition != null && _byDefinition.ContainsKey(definition);
        }

        /// <summary>
        /// The number of a statistic found by its asset name: a value statistic's value or a resource's current value. For
        /// designer-written formulas only; code uses <c>Get(definition)</c>.
        /// </summary>
        public bool TryGetNumber(string name, out float number) {
            foreach (var pair in _byDefinition) {
                if (pair.Key.name != name) continue;
                var value = pair.Value as ValueStatistic;
                number = value != null ? value.Value : ((ResourceStatistic)pair.Value).Current;
                return true;
            }
            number = 0f;
            return false;
        }

        private InvalidOperationException Missing(StatisticDefinition definition) {
            return new InvalidOperationException("The entity has no statistic '" + (definition != null ? definition.name : "(none)") + "'. Add it with the entity's statistic set or entries, or use TryGet.");
        }

        // ---- modifiers ----

        /// <summary>
        /// Applies a modifier to the statistic the target names, or to every statistic with the target's tag (also to ones the
        /// entity gets later). For a resource it changes the maximum. Returns how many statistics took it.
        /// </summary>
        public int AddModifier(StatisticTarget target, in StatisticModifier modifier) {
            var resolved = Resolve(modifier);
            var count = 0;
            if (resolved.Duration > 0f) RefreshTickRate();
            if (target.IsTag) _tagModifiers.Add((target.Tag, resolved));

            foreach (var statistic in _values) {
                if (target.Matches(statistic.Definition) && statistic.AddModifier(resolved)) count++;
            }
            foreach (var resource in _resources) {
                if (target.Matches(resource.Definition) && resource.Maximum.AddModifier(resolved)) count++;
            }
            return count;
        }

        /// <summary>Removes everything this source applied, from every statistic: modifiers and effectors. A source that ends calls this.</summary>
        public void RemoveAll(UniqueId source) {
            _tagModifiers.RemoveAll(entry => entry.Modifier.Source == source);
            foreach (var statistic in _values) statistic.RemoveModifiers(source);
            foreach (var resource in _resources) resource.Maximum.RemoveModifiers(source);
            RemoveEffectors(source);
        }

        /// <summary>Sets the stack count behind a source's magnitude-based modifiers (a status effect gained a stack) and resolves them again.</summary>
        public void SetStacks(UniqueId source, int stacks) {
            for (var i = 0; i < _tagModifiers.Count; i++) {
                if (_tagModifiers[i].Modifier.Source == source && _tagModifiers[i].Modifier.Magnitude != null) {
                    _tagModifiers[i] = (_tagModifiers[i].Tag, _tagModifiers[i].Modifier.WithValue(_tagModifiers[i].Modifier.Magnitude.ResolveFloat(new MagnitudeContext(null, _context.Entity, stacks)), stacks));
                }
            }
            foreach (var statistic in _values) statistic.SetStacks(source, stacks, _context);
            foreach (var resource in _resources) resource.Maximum.SetStacks(source, stacks, _context);
        }

        /// <summary>Resolves every magnitude-based modifier again (a counted tag came or went). Cheap when there are none.</summary>
        public void ReResolveMagnitudes() {
            foreach (var statistic in _values) statistic.ReResolve(_context);
            foreach (var resource in _resources) resource.Maximum.ReResolve(_context);
        }

        /// <summary>Drops every statistic and listener. For an entity that is being destroyed.</summary>
        public void Clear() {
            _values.Clear();
            _resources.Clear();
            _byDefinition.Clear();
            _byName.Clear();
            _tagModifiers.Clear();
            ClearDerived();
            ClearThresholds();
            ClearTicking();
        }

        private StatisticModifier Resolve(in StatisticModifier modifier) {
            if (modifier.Magnitude == null) return modifier;
            return modifier.WithValue(modifier.Magnitude.ResolveFloat(new MagnitudeContext(null, _context.Entity, modifier.Stacks)), modifier.Stacks);
        }

        private void ApplyTagModifiers(ValueStatistic statistic) {
            for (var i = 0; i < _tagModifiers.Count; i++) {
                if (statistic.Definition.HasTag(_tagModifiers[i].Tag)) statistic.AddModifier(_tagModifiers[i].Modifier);
            }
        }

        // ---- events ----

        private void OnValueChanged(ValueStatistic statistic, float previous, float current) {
            Raise(new StatisticChange(statistic.Definition, previous, current, StatisticChangeKind.Effect, default));
            NotifyDependents(statistic.Definition);
            var resource = statistic.Definition as ResourceStatisticDefinition;
            if (resource != null) {
                ResourceStatistic changed;
                // The maximum moved, which can change where the current value sits in its range.
                if (TryGet(resource, out changed) && changed.Maximum == statistic) EvaluateThresholds(changed, default, false, 0f);
            }
        }

        private void OnResourceChanged(ResourceStatistic statistic, StatisticChange change) {
            Raise(change);
            NotifyDependents(statistic.Definition);
            EvaluateThresholds(statistic, change, true, 0f);
        }

        private void RegisterName(StatisticDefinition definition) {
            var key = StatisticFormulaGraph.NameKey(definition.name);
            if (key.Length > 0 && !_byName.ContainsKey(key)) _byName[key] = definition;
        }

        private void AfterAdd() {
            if (_batching) return;
            RebindDerived();
        }

        private void Raise(StatisticChange change) {
            Changed?.Invoke(change);
            if (_events != null) _events.Publish(new StatisticChanged(_owner, change));
        }
    }
}
