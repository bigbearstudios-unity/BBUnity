using System;
using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Support.Validation;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>How a damage resistance reduces damage.</summary>
    public enum ResistanceKind {
        /// <summary>A percentage of the damage (resistances are summed and applied once).</summary>
        Percentage,
        /// <summary>A fixed amount subtracted after the percentages.</summary>
        Flat,
    }

    /// <summary>
    /// Marks a value statistic as a damage resistance: the damage-type tag it resists (Fire) and whether it takes a percentage
    /// or a flat amount off. There is no resistance subclass; effects change a resistance like any value statistic, and a
    /// debuff that lowers every resistance is one modifier aimed at the <c>Resistance</c> tag. Combat reads it.
    /// </summary>
    [Serializable]
    public sealed class Resists : StatisticTrait, ITraitValidator {

        [SerializeField] private TagDefinition _damageType;
        [SerializeField] private ResistanceKind _kind = ResistanceKind.Percentage;

        public TagDefinition DamageType => _damageType;

        public ResistanceKind Kind => _kind;

        public void Validate(TraitValidationContext context, List<ValidationIssue> issues) {
            if (!(context.Definition is ValueStatisticDefinition)) issues.Add(ValidationIssue.Error("'Resists' is for a value statistic, and '" + context.Definition.name + "' is not one.", context.Definition));
            if (_damageType == null) issues.Add(ValidationIssue.Warning("'Resists' on '" + context.Definition.name + "' names no damage type, so it resists nothing.", context.Definition));
        }
    }
}
