using System;
using System.Collections.Generic;
using BBUnity.Combat;
using BBUnity.Conditions;
using BBUnity.Identity;
using BBUnity.Localization;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Movement {

    /// <summary>
    /// One movement ability and its rules (<c>Movement and Physics.md</c>): what asks for it, what stops it, what it costs and how often it
    /// can be used. Abilities are entries in a <see cref="MovementProfileDefinition"/>; an entity runs only the ones it has been granted.
    /// A kind that takes over the body returns a <see cref="MovementAbility"/> from <see cref="CreateRun"/>; a passive kind (a second jump)
    /// returns null and the body reads its numbers.
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class MovementAbilityDefinition {

        [SerializeField] private UniqueId _id = UniqueId.New();
        [SerializeField] private LocalizedText _name;
        [SerializeField] private LocalizedText _description;

        [Header("Use")]
        [SerializeField, Tooltip("The intent that asks for this ability. States and AI find the ability by it.")]
        private TagDefinition _intent;
        [SerializeField, Tooltip("Tags the entity carries while the ability runs (Dashing, Rolling).")]
        private TagSet _grantedTags;
        [SerializeField, Tooltip("The ability cannot start while the entity's tags match this (Stunned). Empty blocks nothing.")]
        private TagQuery _blockedBy;
        [SerializeReference, Tooltip("What must be true to use it (an unlock). Empty asks nothing.")]
        private Condition _requirement;
        [SerializeReference] private List<ActionCost> _costs = new List<ActionCost>();

        [Header("Charges")]
        [SerializeField, Min(0), Tooltip("Milliseconds for one used charge to come back. 0 is at once, unless charges come back on the ground.")]
        private int _cooldownMilliseconds;
        [SerializeField, Min(1)] private int _charges = 1;
        [SerializeField, Tooltip("Touching the ground gives every charge back.")]
        private bool _refillOnGround;

        public UniqueId Id => _id;
        public LocalizedText Name => _name;
        public LocalizedText Description => _description;
        public TagDefinition Intent { get => _intent; set => _intent = value; }
        public TagSet GrantedTags { get => _grantedTags; set => _grantedTags = value; }
        public TagQuery BlockedBy { get => _blockedBy; set => _blockedBy = value; }
        public Condition Requirement { get => _requirement; set => _requirement = value; }
        public List<ActionCost> Costs => _costs;
        public int CooldownMilliseconds { get => _cooldownMilliseconds; set => _cooldownMilliseconds = Mathf.Max(0, value); }
        public int Charges { get => Mathf.Max(1, _charges); set => _charges = Mathf.Max(1, value); }
        public bool RefillOnGround { get => _refillOnGround; set => _refillOnGround = value; }

        /// <summary>The name developers and screens use before there is a translation.</summary>
        public void Rename(string name) {
            _name = LocalizedText.Create(name);
        }

        /// <summary>True when the ability may start from where the body is.</summary>
        public virtual bool CanStartFrom(bool grounded) => true;

        /// <summary>A new run of the ability, or null for a passive one.</summary>
        public virtual MovementAbility CreateRun(Vector2 direction) => null;
    }

    /// <summary>What a running ability asks of the body for one step. The parts it does not own move as usual.</summary>
    public struct AbilityStep {
        public bool OwnsHorizontal;
        public bool OwnsVertical;
        public Vector2 Velocity;
        /// <summary>True when this is the run's last step.</summary>
        public bool Ended;
    }

    /// <summary>One run of an active ability. Plain logic: it is given the step's length and says how the body moves.</summary>
    public abstract class MovementAbility {

        /// <summary>The share of the ability's horizontal speed the body keeps when it ends. 1 keeps it all.</summary>
        public virtual float EndMomentum => 1f;

        public abstract AbilityStep Step(float delta);
    }

    /// <summary>The wrapper of a profile's abilities, so the inspector can offer every kind.</summary>
    [Serializable]
    public sealed class MovementAbilityList {

        [SerializeReference] private List<MovementAbilityDefinition> _abilities = new List<MovementAbilityDefinition>();

        public List<MovementAbilityDefinition> Items => _abilities;
    }
}
