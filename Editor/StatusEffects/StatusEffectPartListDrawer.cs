using System;
using System.Collections.Generic;
using BBUnity.StatusEffects;
using UnityEditor;

namespace BBUnity.Editor.StatusEffects {

    /// <summary>The drawer for a <see cref="StatusEffectPartList"/>: each part with its own fields, a remove button, and an Add button that offers every part class.</summary>
    [CustomPropertyDrawer(typeof(StatusEffectPartList))]
    public sealed class StatusEffectPartListDrawer : TypePickerListDrawer {

        protected override string ListFieldName => "_parts";
        protected override string AddButtonLabel => "Add Part";
        protected override string DropdownTitle => "Parts";

        protected override List<Type> GetAvailableTypes() {
            var types = new List<Type>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<StatusEffectPart>()) {
                if (!type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null) types.Add(type);
            }
            types.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return types;
        }
    }
}
