using BBUnity.Composition;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>
    /// The asset that defines one statistic (Health, Strength, Fire Resistance). It is immutable at run time; each entity gets
    /// its own <see cref="ValueStatistic"/> or <see cref="ResourceStatistic"/> built from it. The kind is the class
    /// (<see cref="ValueStatisticDefinition"/> or <see cref="ResourceStatisticDefinition"/>), so
    /// <c>statistics.Get(definition)</c> returns the right type with no cast. Everything optional is a <see cref="StatisticTrait"/>.
    /// </summary>
    public abstract class StatisticDefinition : TraitedDefinition {

        [SerializeField, Tooltip("Whole numbers round once, on the final value. Fractions are kept as they are unless a Rounded trait says otherwise.")]
        private NumberKind _numberKind = NumberKind.Int;

        [SerializeField, Tooltip("The value statistic's base value before modifiers. Resources start from their base maximum instead.")]
        private float _baseValue;

        [SerializeField, Tooltip("Save this statistic's base value. Leave off for almost everything: a base value is rebuilt from the definition and the entity's set on load, so a rebalance reaches old saves. Turn on only for a base a game sets by hand. A resource's current value is always saved.")]
        private bool _persistBase;

        [SerializeField, Tooltip("Tags on the statistic itself (Resistance), so one modifier can target every statistic that carries a tag.")]
        private TagSet _tags;

        public override System.Type TraitFamily => typeof(StatisticTrait);

        public NumberKind NumberKind => _numberKind;

        public float BaseValue => _baseValue;

        public TagSet Tags => _tags;

        /// <summary>True if the base value is saved (see the field's tooltip). A resource's current value is saved whatever this says.</summary>
        public bool PersistBase => _persistBase;

        public override void Validate(System.Collections.Generic.List<BBUnity.Support.Validation.ValidationIssue> issues) {
            base.Validate(issues);
            if (_persistBase && Has<Derived>()) {
                issues.Add(BBUnity.Support.Validation.ValidationIssue.Warning("'" + name + "' is marked to save its base value but is derived from a formula, so the saved base is recomputed on load and has no effect.", this));
            }
        }

        /// <summary>True if the statistic carries the tag, or a tag below it.</summary>
        public bool HasTag(TagDefinition tag) {
            return TagQuery.Has(_tags.Tags, tag);
        }

        /// <summary>Rounds a final value once, by the rounding rule: the Rounded trait, else nearest for whole numbers and none for fractions.</summary>
        public float Round(float value) {
            var rounding = Get<Rounded>();
            if (rounding == null) return _numberKind == NumberKind.Int ? Rounded.Apply(value, RoundingMode.Nearest, 0) : value;
            return rounding.Round(value);
        }
    }
}
