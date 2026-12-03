using System;
using System.Collections.Generic;
using BBUnity.Combat.HitEffects;
using BBUnity.Composition;
using BBUnity.Conditions;
using BBUnity.Tags;

namespace BBUnity.Combat {

    /// <summary>
    /// An optional feature of a <see cref="CombatActionDefinition"/> (a cooldown, costs, damage, the tags its hits carry). A buff spell
    /// or a potion has no <see cref="DealsDamage"/>, and a parry has no cost: none carries empty fields. The controller asks for the contract
    /// interfaces it needs (<see cref="IHasCooldown"/>, <see cref="IHasCosts"/>), as a container asks items.
    /// </summary>
    [Serializable]
    public abstract class ActionTrait : Trait {
    }

    /// <summary>Milliseconds before the action can be used again.</summary>
    [TraitContract]
    public interface IHasCooldown {
        int Milliseconds { get; }
    }

    /// <summary>What using the action spends.</summary>
    [TraitContract]
    public interface IHasCosts {
        IReadOnlyList<ActionCost> Costs { get; }
    }

    /// <summary>A tag query the user must satisfy to use the action (blocked while Stunned, or requiring Armed).</summary>
    [TraitContract]
    public interface IHasRequirements {
        TagQuery Requirement { get; }
    }

    /// <summary>The damage the action's hits deal, per resource.</summary>
    [TraitContract]
    public interface IDealsDamage {
        IReadOnlyList<DamageEntry> Entries { get; }
    }

    /// <summary>The tags every hit of the action carries.</summary>
    [TraitContract]
    public interface ICarriesTags {
        TagSet Tags { get; }
    }

    /// <summary>The effects played where the action lands, whatever it hits (the spark of the blade).</summary>
    [TraitContract]
    public interface IHasHitEffects {
        HitEffectList Effects { get; }
    }

    /// <summary>What a landed hit does besides damage: apply a status effect, change a resource, and game-type outcomes.</summary>
    [TraitContract]
    public interface IHasOutcomes {
        IReadOnlyList<Outcome> Outcomes { get; }
    }
}
