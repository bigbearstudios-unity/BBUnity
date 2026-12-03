using System;
using System.Collections.Generic;
using BBUnity.Combat.HitEffects;
using BBUnity.Conditions;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>Time before the action can be used again, in milliseconds. 0 is none.</summary>
    [Serializable]
    public sealed class Cooldown : ActionTrait, IHasCooldown {

        [SerializeField, Min(0), Tooltip("Milliseconds after a successful use before it can be used again.")]
        private int _milliseconds = 500;

        public Cooldown() { }

        public Cooldown(int milliseconds) { _milliseconds = milliseconds; }

        public int Milliseconds => _milliseconds;
    }

    /// <summary>What using the action spends. It is used only if every cost can be afforded, and then all are spent together.</summary>
    [Serializable]
    public sealed class Costs : ActionTrait, IHasCosts {

        [SerializeReference] private List<ActionCost> _costs = new List<ActionCost>();

        public Costs() { }

        public Costs(params ActionCost[] costs) { _costs.AddRange(costs); }

        public IReadOnlyList<ActionCost> Items => _costs;

        IReadOnlyList<ActionCost> IHasCosts.Costs => _costs;
    }

    /// <summary>A tag query the user must satisfy to use the action: blocked while Stunned or Silenced, or only while Armed.</summary>
    [Serializable]
    public sealed class Requirements : ActionTrait, IHasRequirements {

        [SerializeField] private TagQuery _requirement;

        public Requirements() { }

        public Requirements(TagQuery requirement) { _requirement = requirement; }

        public TagQuery Requirement => _requirement;
    }

    /// <summary>The damage the action's hits deal: a list of "this resource, this much" entries.</summary>
    [Serializable]
    public sealed class DealsDamage : ActionTrait, IDealsDamage {

        [SerializeField] private List<DamageEntry> _entries = new List<DamageEntry>();

        public DealsDamage() { }

        public DealsDamage(params DamageEntry[] entries) { _entries.AddRange(entries); }

        public IReadOnlyList<DamageEntry> Entries => _entries;
    }

    /// <summary>The tags carried by every hit of the action (Fire, Slash).</summary>
    [Serializable]
    public sealed class CarriesTags : ActionTrait, ICarriesTags {

        [SerializeField] private TagSet _tags;

        public CarriesTags() { }

        public CarriesTags(TagSet tags) { _tags = tags; }

        public TagSet Tags => _tags;
    }

    /// <summary>Effects played at the point of contact every time the action lands, whatever it hits.</summary>
    [Serializable]
    public sealed class PlaysHitEffects : ActionTrait, IHasHitEffects {

        [SerializeField] private HitEffectList _effects = new HitEffectList();

        public PlaysHitEffects() { }

        public PlaysHitEffects(HitEffectList effects) { _effects = effects; }

        public HitEffectList Effects => _effects;
    }

    /// <summary>What a landed hit does besides damage, as a list of outcomes (apply a status effect, change a resource).</summary>
    [Serializable]
    public sealed class OnHitOutcomes : ActionTrait, IHasOutcomes {

        [SerializeReference] private List<Outcome> _outcomes = new List<Outcome>();

        public OnHitOutcomes() { }

        public OnHitOutcomes(params Outcome[] outcomes) { _outcomes.AddRange(outcomes); }

        public IReadOnlyList<Outcome> Outcomes => _outcomes;
    }
}
