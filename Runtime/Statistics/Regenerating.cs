using System;
using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Support.Validation;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>
    /// Effectors on a resource: regeneration, drain and delayed refill. A resource with none costs no ticking. The effectors
    /// follow game time, so they pause with the game and slow with hit stop and the entity's own time scale.
    /// </summary>
    [Serializable]
    public sealed class Regenerating : StatisticTrait, ITraitValidator, ILayerContainer {

        [SerializeReference] private List<ResourceEffector> _effectors = new List<ResourceEffector>();

        public Regenerating() { }

        public Regenerating(params ResourceEffector[] effectors) {
            _effectors = new List<ResourceEffector>(effectors);
        }

        public IReadOnlyList<ResourceEffector> Effectors => _effectors;

        /// <summary>The effectors with any replaced by an override of the same id.</summary>
        public IReadOnlyList<ResourceEffector> EffectorsWith(IReadOnlyList<LayerItem> overrides) {
            if (overrides == null || overrides.Count == 0) return _effectors;
            var result = new List<ResourceEffector>(_effectors.Count);
            foreach (var effector in _effectors) result.Add(ItemOverrides.Pick(effector, overrides));
            return result;
        }

        public void AddNestedItems(List<LayerItem> items) {
            foreach (var effector in _effectors) {
                if (effector != null) items.Add(effector);
            }
        }

        public void Validate(TraitValidationContext context, List<ValidationIssue> issues) {
            if (!(context.Definition is ResourceStatisticDefinition)) issues.Add(ValidationIssue.Error("'Regenerating' is for a resource, and '" + context.Definition.name + "' is not one.", context.Definition));
            if (_effectors.Count == 0) issues.Add(ValidationIssue.Warning("'Regenerating' on '" + context.Definition.name + "' has no effectors.", context.Definition));
            foreach (var effector in _effectors) {
                if (effector == null) issues.Add(ValidationIssue.Warning("'Regenerating' on '" + context.Definition.name + "' has an effector with a missing type.", context.Definition));
                else ItemValidator.Validate(effector, context.Definition, issues);
            }
        }
    }
}
