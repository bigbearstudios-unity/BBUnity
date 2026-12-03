using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

using BBUnity.Combat;
using BBUnity.Editor.Magnitudes;

namespace BBUnity.Editor.Combat {

    /// <summary>
    /// Lays out a DamageEntry as two rows — Target Statistic (a statistic definition)
    /// then Damage (via MagnitudeDrawer) — both of which already have their own
    /// registered drawers, so this just positions them under the labels it wants.
    /// </summary>
    [CustomPropertyDrawer(typeof(DamageEntry))]
    public class DamageEntryDrawer : PropertyDrawer {

        public override VisualElement CreatePropertyGUI(SerializedProperty property) {
            var root = new VisualElement();
            root.Add(new PropertyField(property.FindPropertyRelative("_target"), "Target Statistic"));
            root.Add(MagnitudeDrawer.Create(property.FindPropertyRelative("_damageValue"), "Damage"));
            return root;
        }
    }
}
