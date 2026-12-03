using System;

namespace BBUnity.Composition {

    /// <summary>
    /// Offers a trait on definition kinds outside its family: <c>[TraitFor(typeof(ItemDefinition), typeof(CharacterDefinition))]</c>
    /// puts Weighted on items and on characters that carry things. A cross-family trait never assumes which kind it is on;
    /// it exposes its data only through interfaces.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class TraitForAttribute : Attribute {

        public TraitForAttribute(params Type[] definitionTypes) {
            DefinitionTypes = definitionTypes ?? new Type[0];
        }

        public Type[] DefinitionTypes { get; }
    }

    /// <summary>Offers a trait on every kind of definition (for example "has tags").</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class TraitForAllAttribute : Attribute {
    }

    /// <summary>A definition that has this trait must not also have <see cref="TraitType"/> (or a subclass of it).</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public sealed class ConflictsWithTraitAttribute : Attribute {

        public ConflictsWithTraitAttribute(Type traitType) {
            TraitType = traitType;
        }

        public Type TraitType { get; }
    }

    /// <summary>A definition that has this trait must also have <see cref="TraitType"/> (or a subclass of it).</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public sealed class RequiresTraitAttribute : Attribute {

        public RequiresTraitAttribute(Type traitType) {
            TraitType = traitType;
        }

        public Type TraitType { get; }
    }

    /// <summary>
    /// Marks an interface as a contract a trait provides (<c>IStackable</c>, <c>IWeighted</c>). A definition may have
    /// only one trait that provides a given contract; two is a validation error.
    /// </summary>
    [AttributeUsage(AttributeTargets.Interface, Inherited = false)]
    public sealed class TraitContractAttribute : Attribute {
    }
}
