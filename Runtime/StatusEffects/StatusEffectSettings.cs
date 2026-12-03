using System;
using BBUnity.Conditions;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.StatusEffects {

    /// <summary>How a new application of an effect that is already active is handled.</summary>
    public enum StatusStacking {
        /// <summary>The new application resets the timer (and charges) of the one that is there.</summary>
        Refresh,
        /// <summary>The new application replaces the one that is there; the newer wins.</summary>
        Replace,
        /// <summary>The stack count rises up to the maximum and parts scale with it; the timer is reset.</summary>
        Intensity,
        /// <summary>Every application is its own instance with its own timer.</summary>
        Independent,
        /// <summary>Nothing happens while one is active.</summary>
        Ignore,
    }

    /// <summary>Whose applications count as "the same effect" when stacking.</summary>
    public enum StatusStackScope {
        /// <summary>Applications from the same applier stack with each other; another applier's is separate.</summary>
        PerApplier,
        /// <summary>Every application stacks, whoever applied it.</summary>
        Global,
    }

    /// <summary>
    /// What a status effect is, apart from its parts: its tags, how long it lasts, how it stacks and what blocks it. A definition
    /// with a parent either inherits its parent's settings whole or overrides them whole (the layering rule: whole-item
    /// replacement), so a child never ends up with half of each.
    /// </summary>
    [Serializable]
    public sealed class StatusEffectSettings {

        [SerializeField, Tooltip("Tags describing the effect (Debuff, Poison, Magic). Dispel and resistance match on these.")]
        private TagSet _effectTags;

        [SerializeField, Tooltip("Counted tags the entity has while the effect is active (Stunned).")]
        private TagSet _grantedTags;

        [SerializeField, Min(0f), Tooltip("Seconds the effect lasts. 0 lasts until it is removed.")]
        private float _duration;

        [SerializeField, Min(0), Tooltip("The effect ends after this many uses (hits taken). 0 has no charges.")]
        private int _charges;

        [SerializeReference] private Condition _endsWhen;

        [SerializeField] private StatusStacking _stacking = StatusStacking.Refresh;

        [SerializeField] private StatusStackScope _stackScope = StatusStackScope.PerApplier;

        [SerializeField, Min(1), Tooltip("The most stacks an Intensity effect reaches.")]
        private int _maxStacks = 1;

        [SerializeField, Tooltip("An entity matching this cannot receive the effect (PoisonImmune).")]
        private TagQuery _blockedBy;

        [SerializeField, Tooltip("Saved with the entity. Brief reactions (hit stun) turn this off.")]
        private bool _persist = true;

        public StatusEffectSettings() { }

        public TagSet EffectTags => _effectTags;

        public TagSet GrantedTags => _grantedTags;

        /// <summary>Seconds the effect lasts; 0 until removed.</summary>
        public float Duration => _duration;

        /// <summary>Uses before the effect ends; 0 for none.</summary>
        public int Charges => _charges;

        /// <summary>A condition that ends the effect when it passes ("until hit", "until in water"), checked as time passes. Null for none.</summary>
        public Condition EndsWhen => _endsWhen;

        public StatusStacking Stacking => _stacking;

        public StatusStackScope StackScope => _stackScope;

        public int MaxStacks => _maxStacks < 1 ? 1 : _maxStacks;

        public TagQuery BlockedBy => _blockedBy;

        public bool Persist => _persist;

        // Builders for code and tests; a designer uses the inspector.

        public StatusEffectSettings WithTags(TagSet effectTags, TagSet grantedTags = default) {
            _effectTags = effectTags;
            _grantedTags = grantedTags;
            return this;
        }

        public StatusEffectSettings WithDuration(float seconds, int charges = 0) {
            _duration = seconds;
            _charges = charges;
            return this;
        }

        public StatusEffectSettings WithStacking(StatusStacking stacking, StatusStackScope scope = StatusStackScope.PerApplier, int maxStacks = 1) {
            _stacking = stacking;
            _stackScope = scope;
            _maxStacks = maxStacks;
            return this;
        }

        public StatusEffectSettings WithBlockedBy(TagQuery blockedBy) {
            _blockedBy = blockedBy;
            return this;
        }

        public StatusEffectSettings EndingWhen(Condition condition) {
            _endsWhen = condition;
            return this;
        }

        public StatusEffectSettings NotPersisted() {
            _persist = false;
            return this;
        }
    }
}
