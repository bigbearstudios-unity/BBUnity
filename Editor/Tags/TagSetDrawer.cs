using System.Collections.Generic;

using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

using BBUnity.Editor.Toolkit;
using BBUnity.Tags;

namespace BBUnity.Editor.Tags {

    /// <summary>
    /// How every <see cref="TagSet"/> looks in an inspector, and the three sets of a <see cref="TagQuery"/>: the same section as the
    /// traits. A heading with the count and an Add Tag button, then one card per tag (its name, where it sits under its parent, and a
    /// remove button). Add Tag lists the tags not already in the set by their path (<c>Elemental/Fire</c>).
    /// </summary>
    [CustomPropertyDrawer(typeof(TagSet))]
    public sealed class TagSetDrawer : PropertyDrawer {

        public override VisualElement CreatePropertyGUI(SerializedProperty property) {
            var serializedObject = property.serializedObject;
            var listPath = property.propertyPath + "._tags";
            var title = property.displayName;
            var root = new VisualElement();

            var empty = InspectorElements.CreateHint("No tags.");

            ArrayListElement list = null;
            list = new ArrayListElement(
                serializedObject,
                listPath,
                createBody: element => null,
                getTitle: (element, index) => {
                    var tag = element.objectReferenceValue as TagDefinition;
                    return tag != null ? tag.Name : "(missing tag)";
                },
                onRemoving: null,
                reorderable: false,
                getSubtitle: element => {
                    var tag = element.objectReferenceValue as TagDefinition;
                    return tag != null && tag.Parent != null ? "under " + tag.Parent.Name : null;
                });

            var header = new SectionHeader(title, "Add Tag", button => {
                serializedObject.Update();
                var current = new HashSet<Object>();
                var array = serializedObject.FindProperty(listPath);
                for (var i = 0; i < array.arraySize; i++) current.Add(array.GetArrayElementAtIndex(i).objectReferenceValue);

                var menu = new GenericMenu();
                var any = false;
                foreach (var tag in AllTags()) {
                    if (current.Contains(tag)) continue;
                    any = true;
                    var chosen = tag;
                    menu.AddItem(new GUIContent(PathOf(tag)), false, () => {
                        serializedObject.Update();
                        var tags = serializedObject.FindProperty(listPath);
                        tags.arraySize++;
                        tags.GetArrayElementAtIndex(tags.arraySize - 1).objectReferenceValue = chosen;
                        serializedObject.ApplyModifiedProperties();
                        list.Rebuild();
                    });
                }
                if (!any) menu.AddDisabledItem(new GUIContent("No more tags"));
                menu.DropDown(button.worldBound);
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

        private static List<TagDefinition> AllTags() {
            var tags = new List<TagDefinition>();
            foreach (var guid in AssetDatabase.FindAssets("t:TagDefinition")) {
                var tag = AssetDatabase.LoadAssetAtPath<TagDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (tag != null) tags.Add(tag);
            }
            tags.Sort((a, b) => string.CompareOrdinal(PathOf(a), PathOf(b)));
            return tags;
        }

        // "Elemental/Fire": the tag under its parents. A cycle (reported by validation) is cut after a few steps.
        private static string PathOf(TagDefinition tag) {
            var path = tag.Name;
            var parent = tag.Parent;
            for (var steps = 0; parent != null && steps < 8; steps++) {
                path = parent.Name + "/" + path;
                parent = parent.Parent;
            }
            return path;
        }
    }
}
