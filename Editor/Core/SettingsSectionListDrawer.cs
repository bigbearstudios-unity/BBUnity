using System;
using System.Collections.Generic;
using BBUnity.Core;
using UnityEditor;

namespace BBUnity.Editor.Core {

    /// <summary>The drawer for the list of settings sections: each section with its fields, and an Add button that offers the section types not already there.</summary>
    [CustomPropertyDrawer(typeof(SettingsSectionList))]
    public sealed class SettingsSectionListDrawer : TypePickerListDrawer {

        protected override string ListFieldName => "_sections";
        protected override string AddButtonLabel => "Add Section";
        protected override string DropdownTitle => "Settings Sections";

        protected override List<Type> GetAvailableTypes() {
            var types = new List<Type>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<BBUnitySettingsSection>()) {
                if (!type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null) types.Add(type);
            }
            types.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return types;
        }

        protected override bool CanAdd(Type type, SerializedProperty list) {
            var settings = list.serializedObject.targetObject as BBUnitySettings;
            if (settings == null) return true;
            foreach (var section in settings.Sections.Items) {
                if (section != null && section.GetType() == type) return false;
            }
            return true;
        }

        protected override string DescribeEntry(object instance) {
            var scope = instance == null ? null : BBUnitySettingsSection.ScopeOf(instance.GetType());
            return scope == null ? "no scope declared" : scope.Value == SettingsSectionScope.Runtime ? "ships in builds" : "editor only";
        }
    }
}
