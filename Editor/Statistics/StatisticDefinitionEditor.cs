using BBUnity.Composition;
using BBUnity.Editor.Composition;
using BBUnity.Editor.Toolkit;
using BBUnity.Statistics;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Statistics {

    /// <summary>
    /// The inspector of a statistic definition (a resource or a value statistic): the base layout (settings, inheritance, traits as
    /// cards) with the statistic's tags last.
    /// </summary>
    [CustomEditor(typeof(StatisticDefinition), editorForChildClasses: true)]
    public sealed class StatisticDefinitionEditor : TraitedDefinitionEditor {

        protected override string[] PlacedFields => new[] { "m_Script", "_parent", "_traits", "_tags" };

        protected override string SettingsHeading(TraitedDefinition definition) {
            return definition is ResourceStatisticDefinition ? "Resource statistic" : "Value statistic";
        }

        protected override void AddSections(VisualElement root, TraitedDefinition definition) {
            // The tag drawer is a section of its own (heading, Add Tag, one card per tag), laid out like the traits above it.
            root.Add(new PropertyField(serializedObject.FindProperty("_tags")));
        }
    }
}
