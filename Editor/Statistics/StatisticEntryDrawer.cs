using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Editor.Toolkit;
using BBUnity.Statistics;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Statistics {

    /// <summary>
    /// A statistic set's entry: its statistic and numbers, then the items it replaces. "Override Item" lists the items of the
    /// statistic's behaviors (a threshold, its condition or a reaction, a regeneration effector) and adds a copy of the chosen one to
    /// edit; the copy takes the original's id, so nobody types an id. Removing a row puts the statistic's own item back.
    /// </summary>
    [CustomPropertyDrawer(typeof(StatisticEntry))]
    public sealed class StatisticEntryDrawer : PropertyDrawer {

        private const string OverridesField = "_itemOverrides";

        public override VisualElement CreatePropertyGUI(SerializedProperty property) {
            var serializedObject = property.serializedObject;
            var overridesPath = property.propertyPath + "." + OverridesField;
            var definitionPath = property.propertyPath + "._definition";

            var root = new VisualElement();
            foreach (var child in InspectorElements.VisibleChildren(property)) {
                if (child.name == OverridesField) continue;
                root.Add(new PropertyField(child));
            }

            root.Add(InspectorElements.CreateHeading("Replaced items"));
            var list = new ArrayListElement(
                serializedObject,
                overridesPath,
                createBody: element => {
                    var body = new VisualElement();
                    InspectorElements.AddChildren(body, element);
                    return body;
                },
                getTitle: (element, index) => {
                    var item = element.managedReferenceValue as LayerItem;
                    return item != null ? Describe(item) : "(missing)";
                },
                reorderable: false);
            root.Add(list);

            Button add = null;
            add = new Button(() => {
                serializedObject.UpdateIfRequiredOrScript();
                var definition = serializedObject.FindProperty(definitionPath).objectReferenceValue as StatisticDefinition;
                ShowMenu(add, serializedObject, overridesPath, definition, list);
            }) { text = "Override Item" };
            root.Add(add);
            return root;
        }

        private static void ShowMenu(VisualElement anchor, SerializedObject serializedObject, string overridesPath, StatisticDefinition definition, ArrayListElement list) {
            var menu = new GenericMenu();
            if (definition == null) {
                menu.AddDisabledItem(new GUIContent("Pick a statistic first"));
            } else {
                var already = new HashSet<ItemId>();
                var array = serializedObject.FindProperty(overridesPath);
                for (var i = 0; i < array.arraySize; i++) {
                    var existing = array.GetArrayElementAtIndex(i).managedReferenceValue as LayerItem;
                    if (existing != null) already.Add(existing.Id);
                }

                var any = false;
                foreach (var item in ItemIds.Flatten(definition.Traits)) {
                    if (!item.Id.IsValid || already.Contains(item.Id) || item is Trait) continue;
                    any = true;
                    var chosen = item;
                    menu.AddItem(new GUIContent(Describe(chosen)), false, () => AddOverride(serializedObject, overridesPath, chosen, list));
                }
                if (!any) menu.AddDisabledItem(new GUIContent("Nothing left to override on '" + definition.name + "'"));
            }
            menu.DropDown(anchor.worldBound);
        }

        private static void AddOverride(SerializedObject serializedObject, string overridesPath, LayerItem original, ArrayListElement list) {
            serializedObject.Update();
            var array = serializedObject.FindProperty(overridesPath);
            array.arraySize++;
            array.GetArrayElementAtIndex(array.arraySize - 1).managedReferenceValue = ItemOverrides.ReplacementFor(original);
            serializedObject.ApplyModifiedProperties();
            list.Rebuild();
        }

        private static string Describe(LayerItem item) {
            var threshold = item as StatisticThreshold;
            var label = TypeDropdown.BuildLabel(item.GetType());
            return threshold != null && threshold.Name.Length > 0 ? label + " '" + threshold.Name + "'" : label;
        }
    }
}
