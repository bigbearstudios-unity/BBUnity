using System;
using System.Collections.Generic;
using BBUnity.Magnitudes;
using BBUnity.Statistics;
using BBUnity.Support.Validation;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.StatusEffects {

    // A magnitude multiplied by an effect's resisted strength, so a re-resolve on a stack change keeps the scale.
    internal sealed class ScaledMagnitude : Magnitude {

        private readonly Magnitude _inner;
        private readonly float _scale;

        public ScaledMagnitude(Magnitude inner, float scale) {
            _inner = inner;
            _scale = scale;
        }

        public override int Resolve(StatisticController attacker) { return Mathf.RoundToInt(_inner.Resolve(attacker) * _scale); }

        public override int Resolve(in MagnitudeContext context) { return Mathf.RoundToInt(_inner.ResolveFloat(context) * _scale); }

        public override float ResolveFloat(in MagnitudeContext context) { return _inner.ResolveFloat(context) * _scale; }
    }

    /// <summary>
    /// A statistic modifier for as long as the effect lasts: on one statistic (a resource's maximum) or on every statistic with a tag.
    /// The amount is a magnitude, so "per stack" amounts follow the stack count; with no magnitude the plain value is used.
    /// </summary>
    [Serializable, System.ComponentModel.DisplayName("Modifier")]
    public sealed class ModifierPart : StatusEffectPart {

        [SerializeField, Tooltip("The statistic to change. Leave empty to change every statistic with the tag below.")]
        private StatisticDefinition _statistic;

        [SerializeField, Tooltip("Used when no statistic is set: every statistic with this tag.")]
        private TagDefinition _statisticTag;

        [SerializeField] private ModifierOperation _operation = ModifierOperation.Flat;

        [SerializeField, Tooltip("Used when there is no amount below.")]
        private float _value;

        [SerializeReference] private Magnitude _amount;

        public ModifierPart() { }

        public ModifierPart(StatisticDefinition statistic, ModifierOperation operation, float value) {
            _statistic = statistic;
            _operation = operation;
            _value = value;
        }

        public ModifierPart(StatisticDefinition statistic, ModifierOperation operation, Magnitude amount) {
            _statistic = statistic;
            _operation = operation;
            _amount = amount;
        }

        public StatisticDefinition Statistic => _statistic;

        public ModifierOperation Operation => _operation;

        public override void Validate(Composition.ItemValidationContext context, List<ValidationIssue> issues) {
            if (_statistic == null && _statisticTag == null) issues.Add(ValidationIssue.Warning("A modifier part on '" + context.OwnerName + "' names no statistic and no tag, so it changes nothing.", context.Owner));
        }

        protected override StatusEffectPartInstance Create(StatusEffectContext context) { return new Instance(context, this); }

        private sealed class Instance : StatusEffectPartInstance {

            private readonly ModifierPart _data;

            public Instance(StatusEffectContext context, ModifierPart data) : base(context) { _data = data; }

            public override void OnApplied() {
                var target = _data._statistic != null ? StatisticTarget.Of(_data._statistic) : StatisticTarget.WithTag(_data._statisticTag);
                var scale = Context.MagnitudeScale;
                var modifier = _data._amount != null
                    ? StatisticModifier.FromMagnitude(_data._operation, new ScaledMagnitude(_data._amount, scale), Context.Source, Context.Stacks)
                    : new StatisticModifier(_data._operation, _data._value * scale, Context.Source);
                Context.Entity.Statistics.AddModifier(target, modifier);
            }

            public override void OnStacksChanged(int stacks) {
                Context.Entity.Statistics.SetStacks(Context.Source, stacks);
            }
        }
    }

    /// <summary>What a resource part does to the resource's current value when the effect lands.</summary>
    public enum ResourcePartMode {
        /// <summary>Fill the resource to its maximum (a shield spell).</summary>
        FillToMaximum,
        /// <summary>Add the amount (negative takes away).</summary>
        Add,
        /// <summary>Set the current value to the amount.</summary>
        SetTo,
    }

    /// <summary>A one-off change to a resource's current value when the effect lands: fill a shield, heal a little, set a value.</summary>
    [Serializable, System.ComponentModel.DisplayName("Resource")]
    public sealed class ResourcePart : StatusEffectPart {

        [SerializeField] private ResourceStatisticDefinition _resource;
        [SerializeField] private ResourcePartMode _mode = ResourcePartMode.FillToMaximum;
        [SerializeField] private float _amount;

        public ResourcePart() { }

        public ResourcePart(ResourceStatisticDefinition resource, ResourcePartMode mode, float amount = 0f) {
            _resource = resource;
            _mode = mode;
            _amount = amount;
        }

        public override void Validate(Composition.ItemValidationContext context, List<ValidationIssue> issues) {
            if (_resource == null) issues.Add(ValidationIssue.Warning("A resource part on '" + context.OwnerName + "' names no resource, so it changes nothing.", context.Owner));
        }

        protected override StatusEffectPartInstance Create(StatusEffectContext context) { return new Instance(context, this); }

        private sealed class Instance : StatusEffectPartInstance {

            private readonly ResourcePart _data;

            public Instance(StatusEffectContext context, ResourcePart data) : base(context) { _data = data; }

            public override void OnApplied() {
                ResourceStatistic resource;
                if (_data._resource == null || !Context.Entity.Statistics.TryGet(_data._resource, out resource)) return;
                var amount = _data._amount * Context.MagnitudeScale;
                switch (_data._mode) {
                    case ResourcePartMode.FillToMaximum: resource.Set(resource.Maximum.Value, Context.Source); break;
                    case ResourcePartMode.Add: resource.Change(amount, StatisticChangeKind.Effect, Context.Source); break;
                    default: resource.Set(amount, Context.Source); break;
                }
            }
        }
    }

    /// <summary>A regeneration or drain on a resource for as long as the effect lasts (an effector held by the effect).</summary>
    [Serializable, System.ComponentModel.DisplayName("Effector")]
    public sealed class EffectorPart : StatusEffectPart {

        [SerializeField] private ResourceStatisticDefinition _resource;
        [SerializeReference] private ResourceEffector _effector;

        public EffectorPart() { }

        public EffectorPart(ResourceStatisticDefinition resource, ResourceEffector effector) {
            _resource = resource;
            _effector = effector;
        }

        public override void Validate(Composition.ItemValidationContext context, List<ValidationIssue> issues) {
            if (_resource == null) issues.Add(ValidationIssue.Warning("An effector part on '" + context.OwnerName + "' names no resource, so it changes nothing.", context.Owner));
            if (_effector == null) issues.Add(ValidationIssue.Warning("An effector part on '" + context.OwnerName + "' has no effector.", context.Owner));
        }

        protected override StatusEffectPartInstance Create(StatusEffectContext context) { return new Instance(context, this); }

        private sealed class Instance : StatusEffectPartInstance {

            private readonly EffectorPart _data;

            public Instance(StatusEffectContext context, EffectorPart data) : base(context) { _data = data; }

            public override void OnApplied() {
                if (_data._resource == null || _data._effector == null) return;
                Context.Entity.Statistics.AddEffector(_data._resource, _data._effector, Context.Source);
            }
        }
    }

    /// <summary>Extra counted tags for as long as the effect lasts, beyond the effect's own granted tags.</summary>
    [Serializable, System.ComponentModel.DisplayName("Tags")]
    public sealed class TagPart : StatusEffectPart {

        [SerializeField] private TagSet _tags;

        public TagPart() { }

        public TagPart(TagSet tags) { _tags = tags; }

        protected override StatusEffectPartInstance Create(StatusEffectContext context) { return new Instance(context, this); }

        private sealed class Instance : StatusEffectPartInstance {

            private readonly TagPart _data;

            public Instance(StatusEffectContext context, TagPart data) : base(context) { _data = data; }

            public override void OnApplied() {
                var tags = _data._tags.Tags;
                for (var i = 0; i < tags.Count; i++) {
                    if (tags[i] != null) Context.Entity.Tags.Add(tags[i], Context.Source);
                }
            }
        }
    }

    /// <summary>Whether a periodic part takes from the resource or gives to it.</summary>
    public enum PeriodicKind {
        Damage,
        Restore,
    }

    /// <summary>
    /// Every interval, takes an amount from a chosen resource or gives it (Health for poison, Mana for mana burn). The amount is a
    /// magnitude (a per-stack one scales with the stacks) times the effect's resisted strength. Damage goes through the entity's
    /// <see cref="BBUnity.Combat.DamageReceiver"/> as an indirect hit from the applier, so resistances to its damage type and the damage order
    /// (a shield) apply, and an interceptor may take it; turn on "Bypass mitigation" to change the resource directly instead.
    /// </summary>
    [Serializable, System.ComponentModel.DisplayName("Periodic")]
    public sealed class PeriodicPart : StatusEffectPart {

        private const int MaximumStepsPerTick = 100;

        [SerializeField] private ResourceStatisticDefinition _resource;
        [SerializeField] private PeriodicKind _kind = PeriodicKind.Damage;
        [SerializeField, Min(0.01f), Tooltip("Seconds between each change.")] private float _interval = 1f;
        [SerializeField, Tooltip("Used when there is no amount below.")] private float _value = 1f;
        [SerializeReference] private Magnitude _amount;
        [SerializeField, Tooltip("Damage only: the damage type (Poison) that picks the entity's matching resistances.")] private TagDefinition _damageType;
        [SerializeField, Tooltip("Damage only: change the resource directly, skipping resistances, the damage order and interceptors.")] private bool _bypassMitigation;

        public PeriodicPart() { }

        /// <summary>The damage type (Poison) the part's damage carries, or null.</summary>
        public TagDefinition DamageType => _damageType;

        public bool BypassMitigation => _bypassMitigation;

        public PeriodicPart OfType(TagDefinition damageType) {
            _damageType = damageType;
            return this;
        }

        public PeriodicPart Bypassing() {
            _bypassMitigation = true;
            return this;
        }

        public PeriodicPart(ResourceStatisticDefinition resource, PeriodicKind kind, float interval, float value) {
            _resource = resource;
            _kind = kind;
            _interval = interval;
            _value = value;
        }

        public PeriodicPart(ResourceStatisticDefinition resource, PeriodicKind kind, float interval, Magnitude amount) {
            _resource = resource;
            _kind = kind;
            _interval = interval;
            _amount = amount;
        }

        public override void Validate(Composition.ItemValidationContext context, List<ValidationIssue> issues) {
            if (_resource == null) issues.Add(ValidationIssue.Warning("A periodic part on '" + context.OwnerName + "' names no resource, so it changes nothing.", context.Owner));
            if (_interval <= 0f) issues.Add(ValidationIssue.Error("A periodic part on '" + context.OwnerName + "' needs an interval above zero.", context.Owner));
        }

        protected override StatusEffectPartInstance Create(StatusEffectContext context) { return new Instance(context, this); }

        private sealed class Instance : StatusEffectPartInstance {

            private readonly PeriodicPart _data;
            private float _elapsed;

            public Instance(StatusEffectContext context, PeriodicPart data) : base(context) { _data = data; }

            public override void OnTick(float delta) {
                if (_data._resource == null || _data._interval <= 0f) return;
                _elapsed += delta;
                var steps = 0;
                while (_elapsed >= _data._interval && steps < MaximumStepsPerTick) {
                    _elapsed -= _data._interval;
                    steps++;
                    Apply();
                }
                if (steps == MaximumStepsPerTick) _elapsed = 0f;
            }

            private void Apply() {
                ResourceStatistic resource;
                if (!Context.Entity.Statistics.TryGet(_data._resource, out resource)) return;
                var scale = Context.MagnitudeScale;
                var amount = _data._amount != null
                    ? _data._amount.ResolveFloat(new MagnitudeContext(null, Context.Entity, Context.Stacks)) * scale
                    : _data._value * scale;
                if (_data._kind != PeriodicKind.Damage) {
                    resource.Restore(amount, Context.Applier, Context.Effect.Definition);
                } else if (_data._bypassMitigation) {
                    resource.Damage(amount, Context.Applier, Context.Effect.Definition);
                } else {
                    var hit = new BBUnity.Combat.HitInfo(new[] { new BBUnity.Combat.StatisticDamage(_data._resource, amount, _data._damageType) }, null, null,
                        new BBUnity.Entities.EntityRef(Context.Applier), null, false, Context.Effect.Definition, true);
                    Context.Entity.Damage.Receive(hit);
                }
            }
        }
    }
}
