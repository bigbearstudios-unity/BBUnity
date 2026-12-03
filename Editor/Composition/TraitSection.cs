using System;
using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Editor.Toolkit;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Composition {

    /// <summary>
    /// The "Traits" section of a traited definition's inspector: a heading with the count and an Add Trait button, then one card per
    /// trait (a folding title bar with the move and remove buttons, and the trait's fields below), or a short line when there are none.
    /// </summary>
    internal static class TraitSection {

        /// <summary>The trait classes the definition accepts, sorted by name. Test fixtures are left out.</summary>
        public static List<Type> AvailableTypes(TraitedDefinition definition) {
            var types = new List<Type>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<Trait>()) {
                if (type.IsAbstract || type.GetConstructor(Type.EmptyTypes) == null || TypeDropdown.IsTestOnly(type)) continue;
                if (definition == null || definition.Accepts(type)) types.Add(type);
            }
            types.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return types;
        }

        /// <summary>"RegeneratingTrait" as "Regenerating": the card's title. A DisplayName on the class wins.</summary>
        public static string TitleOf(Type type) {
            var displayName = (System.ComponentModel.DisplayNameAttribute)Attribute.GetCustomAttribute(type, typeof(System.ComponentModel.DisplayNameAttribute), false);
            if (displayName != null && !string.IsNullOrEmpty(displayName.DisplayName)) return displayName.DisplayName;
            var name = type.Name;
            foreach (var suffix in new[] { "Trait", "Part" }) {
                if (name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.Ordinal)) { name = name.Substring(0, name.Length - suffix.Length); break; }
            }
            return ObjectNames.NicifyVariableName(name);
        }

        public static VisualElement Create(SerializedObject serializedObject, TraitedDefinition definition, Action changed) {
            return Create(serializedObject, "_traits._traits", "Traits", "Add Trait", () => AvailableTypes(definition), "No traits. Add one to give this definition behavior.", changed);
        }

        /// <summary>A card list over any [SerializeReference] list: the traits of a definition, or the parts of a status effect.</summary>
        public static VisualElement Create(SerializedObject serializedObject, string listPath, string title, string addLabel, Func<List<Type>> getTypes, string emptyText, Action changed) {
            var root = new VisualElement();
            var empty = InspectorElements.CreateHint(emptyText);

            var list = new ArrayListElement(
                serializedObject,
                listPath,
                createBody: element => {
                    var body = new VisualElement();
                    InspectorElements.AddChildren(body, element);
                    return body;
                },
                getTitle: (element, index) => element.managedReferenceValue != null ? TitleOf(element.managedReferenceValue.GetType()) : "(missing class)",
                onRemoving: null,
                collapsible: true,
                getSubtitle: element => element.managedReferenceValue != null ? Category(element.managedReferenceValue.GetType()) : null);

            var header = new SectionHeader(title, addLabel, button => {
                var dropdown = new TypeDropdown(new AdvancedDropdownState(), getTypes(), type => {
                    serializedObject.Update();
                    var traits = serializedObject.FindProperty(listPath);
                    traits.arraySize++;
                    traits.GetArrayElementAtIndex(traits.arraySize - 1).managedReferenceValue = Activator.CreateInstance(type);
                    serializedObject.ApplyModifiedProperties();
                    list.Rebuild();
                    changed?.Invoke();
                }, title);
                dropdown.Show(button.worldBound);
            });
            header.SetCount(0);

            list.Rebuilt += () => {
                serializedObject.UpdateIfRequiredOrScript();
                var count = serializedObject.FindProperty(listPath).arraySize;
                header.SetCount(count);
                empty.style.display = count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            };

            root.Add(header);
            root.Add(empty);
            root.Add(list);
            return root;
        }

        // The last namespace segment, a hint of where the trait comes from (Statistics, Combat).
        private static string Category(Type type) {
            if (string.IsNullOrEmpty(type.Namespace)) return null;
            var segments = type.Namespace.Split('.');
            return segments[segments.Length - 1];
        }
    }
}
