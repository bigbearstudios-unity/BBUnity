using System;
using System.Collections.Generic;
using BBUnity.Movement;
using UnityEditor;

namespace BBUnity.Editor.Movement {

    /// <summary>The drawer for a profile's abilities: each with its own fields, a remove button, and an Add button that offers every kind.</summary>
    [CustomPropertyDrawer(typeof(MovementAbilityList))]
    public sealed class MovementAbilityListDrawer : TypePickerListDrawer {

        protected override string ListFieldName => "_abilities";
        protected override string AddButtonLabel => "Add Ability";
        protected override string DropdownTitle => "Abilities";

        protected override List<Type> GetAvailableTypes() {
            var types = new List<Type>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<MovementAbilityDefinition>()) {
                if (!type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null) types.Add(type);
            }
            types.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return types;
        }
    }
}
