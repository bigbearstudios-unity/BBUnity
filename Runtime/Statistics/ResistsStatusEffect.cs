using System;
using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Support.Validation;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>What a status-effect resistance reduces. A game chooses any mix.</summary>
    [Flags]
    public enum StatusResistanceEffects {
        None = 0,
        /// <summary>The chance the effect lands at all.</summary>
        Chance = 1,
        /// <summary>How long the effect lasts.</summary>
        Duration = 2,
        /// <summary>How strong the effect is.</summary>
        Magnitude = 4,
    }

    /// <summary>
    /// Marks a value statistic as a resistance to status effects: the effect tag it resists (Poison) and which of chance,
    /// duration and magnitude it reduces. The sibling of <see cref="Resists"/>; the application pipeline reads it
    /// (Status Effects.md).
    /// </summary>
    [Serializable]
    public sealed class ResistsStatusEffect : StatisticTrait, ITraitValidator {

        [SerializeField] private TagDefinition _effectTag;
        [SerializeField] private StatusResistanceEffects _reduces = StatusResistanceEffects.Chance;

        public TagDefinition EffectTag => _effectTag;

        public StatusResistanceEffects Reduces => _reduces;

        public void Validate(TraitValidationContext context, List<ValidationIssue> issues) {
            if (!(context.Definition is ValueStatisticDefinition)) issues.Add(ValidationIssue.Error("'ResistsStatusEffect' is for a value statistic, and '" + context.Definition.name + "' is not one.", context.Definition));
            if (_effectTag == null) issues.Add(ValidationIssue.Warning("'ResistsStatusEffect' on '" + context.Definition.name + "' names no effect tag, so it resists nothing.", context.Definition));
            if (_reduces == StatusResistanceEffects.None) issues.Add(ValidationIssue.Warning("'ResistsStatusEffect' on '" + context.Definition.name + "' reduces nothing.", context.Definition));
        }
    }
}
