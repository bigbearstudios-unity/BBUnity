using System;
using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Entities.Building;
using BBUnity.Support.Validation;

namespace BBUnity.Composition.Tests {

    [TraitContract] public interface IStackable { int MaxStack { get; } }
    [TraitContract] public interface IWeighted { float Weight { get; } }
    public interface INotAContract { }

    [Serializable, ConflictsWithTrait(typeof(UniqueTrait))]
    public class StackTrait : ItemTrait, IStackable, INotAContract { public int Max = 20; public int MaxStack => Max; }

    [Serializable] public class SecondStackTrait : ItemTrait, IStackable { public int MaxStack => 5; }
    [Serializable] public class UniqueTrait : ItemTrait { }
    [Serializable] public class ContainableTrait : ItemTrait { }

    [Serializable, RequiresTrait(typeof(ContainableTrait))]
    public class EquippableTrait : ItemTrait { }

    [Serializable, TraitFor(typeof(TestItemDefinition), typeof(EntityDefinition))]
    public class WeightedTrait : Trait, IWeighted { public float Kilos = 2f; public float Weight => Kilos; }

    [Serializable, TraitForAll]
    public class AnywhereTrait : Trait { }

    [Serializable] public class OnlyForEntitiesTrait : EntityTrait { }
    [Serializable] public class OnlyForCharactersTrait : CharacterTrait { }
    [Serializable] public class NoAttributeRootTrait : Trait { }

    [Serializable]
    public class NeedsContainerWarningTrait : ItemTrait, ITraitValidator {
        public void Validate(TraitValidationContext context, List<ValidationIssue> issues) {
            if (!context.Has<ContainableTrait>()) issues.Add(ValidationIssue.Warning("Not containable.", context.Definition));
        }
    }
}
