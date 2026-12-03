using System;
using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Editor.Composition;
using BBUnity.StatusEffects;
using UnityEditor;
using UnityEngine.UIElements;

namespace BBUnity.Editor.StatusEffects {

    /// <summary>The inspector of a status effect: the base layout (settings, inheritance, traits as cards) with the effect's parts as cards below.</summary>
    [CustomEditor(typeof(StatusEffectDefinition), editorForChildClasses: true)]
    public sealed class StatusEffectDefinitionEditor : TraitedDefinitionEditor {

        protected override string[] PlacedFields => new[] { "m_Script", "_parent", "_traits", "_parts" };

        protected override string SettingsHeading(TraitedDefinition definition) {
            return "Status effect";
        }

        protected override void AddSections(VisualElement root, TraitedDefinition definition) {
            root.Add(TraitSection.Create(serializedObject, "_parts._parts", "Parts", "Add Part", AvailableParts, "No parts. Add one to make the effect do something.", Redraw));
        }

        private static List<Type> AvailableParts() {
            var types = new List<Type>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<StatusEffectPart>()) {
                if (!type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null && !TypeDropdown.IsTestOnly(type)) types.Add(type);
            }
            types.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return types;
        }
    }
}
