using UnityEditor;
using UnityEngine.UIElements;

using BBUnity.Editor.Toolkit;
using BBUnity.Statistics;

namespace BBUnity.Editor.Statistics {

    /// <summary>
    /// The inspector of a StatisticController. The statistics are the entity's model's, built from its definition (set on
    /// the Entity component), so there is nothing to add here; it only says where they come from.
    /// </summary>
    [CustomEditor(typeof(StatisticController), editorForChildClasses: true)]
    public class StatisticControllerEditor : UnityEditor.Editor {

        public override VisualElement CreateInspectorGUI() {
            VisualElement root = InspectorElements.CreateDefault(serializedObject, GetExcludedProperties());

            root.Add(new HelpBox("The statistics come from the Source Definition on this GameObject's Entity.", HelpBoxMessageType.Info));

            CreateAdditionalContent(root);

            return root;
        }

        // Overridden by a subclass's inspector to also exclude the fields it draws itself, so they aren't drawn twice
        // — once by the default pass, once by CreateAdditionalContent().
        protected virtual string[] GetExcludedProperties() {
            return new[] { "m_Script" };
        }

        // Extension point for a subclass's own inspector content .
        protected virtual void CreateAdditionalContent(VisualElement root) { }
    }
}
