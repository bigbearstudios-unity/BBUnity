using System;
using System.Collections.Generic;
using BBUnity.Composition;
using UnityEditor;

namespace BBUnity.Editor.Composition {

    /// <summary>
    /// The drawer for a <see cref="TraitList"/>: each trait shown with its own fields, a remove button, and an Add button
    /// that offers the trait classes the owning definition accepts (its family and any trait marked for it).
    /// </summary>
    [CustomPropertyDrawer(typeof(TraitList))]
    public sealed class TraitListDrawer : TypePickerListDrawer {

        protected override string ListFieldName => "_traits";
        protected override string AddButtonLabel => "Add Trait";
        protected override string DropdownTitle => "Traits";

        protected override List<Type> GetAvailableTypes() {
            var types = new List<Type>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<Trait>()) {
                if (!type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null) types.Add(type);
            }
            types.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return types;
        }

        protected override bool CanAdd(Type type, SerializedProperty list) {
            var definition = list.serializedObject.targetObject as TraitedDefinition;
            return definition == null || definition.Accepts(type);
        }
    }
}
