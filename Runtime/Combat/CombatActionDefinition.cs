using UnityEngine;

using System;
using System.Collections.Generic;
using BBUnity.Combat.HitEffects;
using BBUnity.Composition;
using BBUnity.Tags;

namespace BBUnity.Combat {

    /// <summary>
    /// Something a combatant can do that affects another entity, defined as an asset rather than on the entity: an attack, a spell, a
    /// parry, a potion. The definition holds only an id, a name and an optional parent (Fireball, then Greater Fireball); everything else is an
    /// <see cref="ActionTrait"/>: <see cref="Cooldown"/>, <see cref="Costs"/>, <see cref="Requirements"/>, <see cref="DealsDamage"/>, <see cref="CarriesTags"/>,
    /// <see cref="PlaysHitEffects"/> and <see cref="OnHitOutcomes"/>. An action carries only the traits it needs. A game subclasses it, or
    /// writes its own traits, for whatever else its actions need (a parry's window, a fireball's range).
    /// <para>
    /// The old fields (a cooldown, tags, hit effects and damage entries held directly) are kept, hidden, so existing assets keep working: the properties
    /// below read the trait when there is one and the old field otherwise. A migration (Todos 5.4) moves them into traits.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "Action_", menuName = "BBUnity/Combat/Combat Action Definition")]
    public class CombatActionDefinition : TraitedDefinition {

        [SerializeField, HideInInspector] private int _cooldown;

        // From before tags were a TagSet. The tag migration moves it into _tagSet and empties it.
        [SerializeField, HideInInspector] private List<TagDefinition> _tags = new List<TagDefinition>();

        [SerializeField, HideInInspector] private TagSet _tagSet;

        [SerializeField, HideInInspector] private HitEffectList _hitEffects = new HitEffectList();

        [SerializeField, HideInInspector] private List<DamageEntry> _damageEntries = new List<DamageEntry>();

        public override Type TraitFamily => typeof(ActionTrait);

        /// <summary>Milliseconds before reuse: the cooldown trait's, else the old field's. 0 means none.</summary>
        public int Cooldown {
            get {
                var trait = Get<IHasCooldown>();
                return trait != null ? trait.Milliseconds : _cooldown;
            }
        }

        /// <summary>The tags every hit carries.</summary>
        public TagSet Tags {
            get {
                var trait = Get<ICarriesTags>();
                return trait != null ? trait.Tags : TagSet.Combine(_tagSet, _tags);
            }
        }

        public HitEffectList HitEffects {
            get {
                var trait = Get<IHasHitEffects>();
                return trait != null ? trait.Effects : _hitEffects;
            }
        }

        public IReadOnlyList<DamageEntry> DamageEntries {
            get {
                var trait = Get<IDealsDamage>();
                return trait != null ? trait.Entries : _damageEntries;
            }
        }

        /// <summary>What using the action spends; empty when it costs nothing.</summary>
        public IReadOnlyList<ActionCost> ActionCosts {
            get {
                var trait = Get<IHasCosts>();
                return trait != null ? trait.Costs : Array.Empty<ActionCost>();
            }
        }

        /// <summary>How far the action reaches, or null when it has no range limit.</summary>
        public float? Reach {
            get {
                var trait = Get<IHasReach>();
                return trait != null ? trait.Distance : (float?)null;
            }
        }

        /// <summary>Whether the action hurts friends at full damage whatever the friendly fire setting says.</summary>
        public bool HitsAllies {
            get {
                var trait = Get<IHasHitPermissions>();
                return trait != null && trait.HitsAllies;
            }
        }

        /// <summary>Whether the action can hurt the one who used it.</summary>
        public bool SelfDamage {
            get {
                var trait = Get<IHasHitPermissions>();
                return trait != null && trait.SelfDamage;
            }
        }

        /// <summary>The tags the user must satisfy to use the action; an empty query when it has none.</summary>
        public TagQuery Requirement {
            get {
                var trait = Get<IHasRequirements>();
                return trait != null ? trait.Requirement : default;
            }
        }
    }
}
