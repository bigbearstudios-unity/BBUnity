using System;
using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Support.Validation;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>
    /// Conditions on a resource and their reactions: Staggered while Poise is at its minimum, a Flinched event when 100 damage
    /// lands within two seconds, a tag below a quarter of health. The thresholds are evaluated after every change to the
    /// resource, so the resource needs no knowledge of what its thresholds do.
    /// </summary>
    [BBUnityMovedFrom(null, null, "Thresholds")]
    [Serializable]
    public sealed class StatisticThresholds : StatisticTrait, ITraitValidator, ILayerContainer {

        [SerializeField] private List<StatisticThreshold> _thresholds = new List<StatisticThreshold>();

        public StatisticThresholds() { }

        public StatisticThresholds(params StatisticThreshold[] thresholds) {
            _thresholds = new List<StatisticThreshold>(thresholds);
        }

        public IReadOnlyList<StatisticThreshold> Items => _thresholds;

        /// <summary>The thresholds with any replaced by an override of the same id, or with a part of them replaced (see <see cref="StatisticThreshold.WithOverrides"/>).</summary>
        public IReadOnlyList<StatisticThreshold> ItemsWith(IReadOnlyList<LayerItem> overrides) {
            if (overrides == null || overrides.Count == 0) return _thresholds;
            var result = new List<StatisticThreshold>(_thresholds.Count);
            foreach (var threshold in _thresholds) {
                var picked = ItemOverrides.Pick(threshold, overrides);
                result.Add(ReferenceEquals(picked, threshold) && threshold != null ? threshold.WithOverrides(overrides) : picked);
            }
            return result;
        }

        public void AddNestedItems(List<LayerItem> items) {
            foreach (var threshold in _thresholds) {
                if (threshold != null) items.Add(threshold);
            }
        }

        public void Validate(TraitValidationContext context, List<ValidationIssue> issues) {
            var name = context.Definition.name;
            if (!(context.Definition is ResourceStatisticDefinition)) issues.Add(ValidationIssue.Error("'StatisticThresholds' is for a resource, and '" + name + "' is not one.", context.Definition));
            if (_thresholds.Count == 0) issues.Add(ValidationIssue.Warning("'StatisticThresholds' on '" + name + "' has none.", context.Definition));

            foreach (var threshold in _thresholds) {
                if (threshold == null) continue;
                ItemValidator.Validate(threshold, context.Definition, issues);
                var label = "threshold '" + threshold.Name + "' on '" + name + "'";
                if (threshold.Condition == null) issues.Add(ValidationIssue.Warning("The " + label + " has no condition (or its type is missing).", context.Definition));
                else ItemValidator.Validate(threshold.Condition, context.Definition, issues);
                if (threshold.Reactions.Count == 0) issues.Add(ValidationIssue.Warning("The " + label + " does nothing: it has no reactions.", context.Definition));
                foreach (var reaction in threshold.Reactions) {
                    if (reaction == null) { issues.Add(ValidationIssue.Warning("The " + label + " has a reaction with a missing type.", context.Definition)); continue; }
                    ItemValidator.Validate(reaction, context.Definition, issues);
                    var problem = reaction.Problem;
                    if (problem != null) issues.Add(ValidationIssue.Warning("The " + label + ": " + problem, context.Definition));
                }
            }
        }
    }
}
