using System.Collections.Generic;
using BBUnity.Support.Validation;

namespace BBUnity.Composition {

    /// <summary>What a trait's validator can see: the definition and all of its effective traits.</summary>
    public sealed class TraitValidationContext {

        public TraitValidationContext(TraitedDefinition definition, IReadOnlyList<Trait> traits) {
            Definition = definition;
            Traits = traits;
        }

        public TraitedDefinition Definition { get; }

        /// <summary>The definition's own traits followed by those from its trait sets.</summary>
        public IReadOnlyList<Trait> Traits { get; }

        public bool Has<T>() where T : class {
            foreach (var trait in Traits) {
                if (trait is T) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Implemented by a trait that has rules about the rest of the definition which the attributes cannot say (a stackable
    /// item with a stateful trait, equippable with no slot). It reports errors, warnings and suggested fixes.
    /// </summary>
    public interface ITraitValidator {
        void Validate(TraitValidationContext context, List<ValidationIssue> issues);
    }
}
