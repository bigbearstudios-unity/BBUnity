using System;
using System.Collections.Generic;
using System.Linq;
using BBUnity.Conditions;
using BBUnity.Editor.Toolkit;
using UnityEditor;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Conditions {

    /// <summary>"Pick a concrete type, then edit its fields inline" for any single [SerializeReference] <see cref="Condition"/> field.</summary>
    [CustomPropertyDrawer(typeof(Condition), useForChildren: true)]
    public sealed class ConditionDrawer : PropertyDrawer {

        private static List<Type> _cachedTypes;

        public override VisualElement CreatePropertyGUI(SerializedProperty property) {
            return new ManagedReferenceField(property, property.displayName, GetAvailableTypes, "Condition");
        }

        private static List<Type> GetAvailableTypes() {
            if (_cachedTypes == null) {
                _cachedTypes = TypeCache.GetTypesDerivedFrom<Condition>()
                    .Where(t => !t.IsAbstract && !t.IsNested && t.GetConstructor(Type.EmptyTypes) != null)
                    .OrderBy(t => t.FullName, StringComparer.Ordinal)
                    .ToList();
            }
            return _cachedTypes;
        }
    }
}
