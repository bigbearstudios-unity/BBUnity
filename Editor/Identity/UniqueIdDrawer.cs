using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

using BBUnity.Identity;

namespace BBUnity.Editor.Identity {

    /// <summary>
    /// How a <see cref="UniqueId"/> looks in an inspector: one read-only row with a Copy button, with no foldout. Ids are assigned by
    /// tools (<c>UniqueIdAssigner</c>) and never typed.
    /// </summary>
    [CustomPropertyDrawer(typeof(UniqueId))]
    public sealed class UniqueIdDrawer : PropertyDrawer {

        public override VisualElement CreatePropertyGUI(SerializedProperty property) {
            var text = property.FindPropertyRelative("_text");

            var row = new VisualElement();
            row.AddToClassList("unity-base-field");
            row.AddToClassList("unity-base-field__aligned");
            row.style.flexDirection = FlexDirection.Row;

            var label = new Label(property.displayName);
            label.AddToClassList("unity-base-field__label");
            row.Add(label);

            var field = new TextField { value = text != null ? text.stringValue : string.Empty, isReadOnly = true };
            field.style.flexGrow = 1;
            row.Add(field);

            var copy = new Button(() => EditorGUIUtility.systemCopyBuffer = field.value) { text = "Copy" };
            row.Add(copy);
            return row;
        }
    }
}
