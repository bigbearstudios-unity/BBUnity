using System;
using System.Collections.Generic;
using BBUnity.Editor.Toolkit;
using BBUnity.Statistics;
using BBUnity.Support.Validation;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Statistics {

    /// <summary>
    /// The inspector of a statistic set. With a parent it shows every statistic the set ends up with as inherited, overridden or own,
    /// and which set each comes from, with Override and Revert to parent. An override is a copy of the parent's
    /// entry, edited in the entries list like any other. It also offers "New Child Set" and lists what validation says.
    /// </summary>
    [CustomEditor(typeof(StatisticSetDefinition))]
    public sealed class StatisticSetDefinitionEditor : UnityEditor.Editor {

        private VisualElement _root;

        public override VisualElement CreateInspectorGUI() {
            _root = new VisualElement();
            Populate();
            return _root;
        }

        private void Populate() {
            _root.Clear();
            var set = (StatisticSetDefinition)target;

            _root.Add(CreateToolbar(set));
            if (set.Parent != null) _root.Add(CreateLayersPanel(set));
            _root.Add(InspectorElements.CreateDefault(serializedObject));
            _root.Bind(serializedObject);
            _root.Add(CreateValidation(set));
        }

        // The actions change the set directly (with Undo), then the whole inspector is drawn again so the entries list and the panel agree.
        private void Apply(Action action) {
            action();
            serializedObject.Update();
            Populate();
        }

        private VisualElement CreateToolbar(StatisticSetDefinition set) {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.Add(new Button(() => CreateChild(set)) { text = "New Child Set" });
            return row;
        }

        private static void CreateChild(StatisticSetDefinition parent) {
            var path = AssetDatabase.GetAssetPath(parent);
            var folder = string.IsNullOrEmpty(path) ? "Assets" : System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            var name = parent.Name + " Child";
            var child = CreateInstance<StatisticSetDefinition>();
            child.name = name;
            child.SetParent(parent);
            AssetDatabase.CreateAsset(child, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + name + ".asset"));

            // A definition is named on creation, which also gives it its id.
            var serialized = new SerializedObject(child);
            var nameProperty = serialized.FindProperty("_name");
            if (nameProperty != null) nameProperty.stringValue = name;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(child);
            AssetDatabase.SaveAssets();

            Selection.activeObject = child;
            EditorGUIUtility.PingObject(child);
        }

        private VisualElement CreateLayersPanel(StatisticSetDefinition set) {
            var box = InspectorElements.CreateBox();
            box.Add(InspectorElements.CreateHeading("Resolved statistics (with '" + set.Parent.name + "')"));

            var rows = StatisticSetLayers.Build(set);
            if (rows.Count == 0) box.Add(new Label("No statistics."));

            foreach (var row in rows) {
                var line = new VisualElement();
                line.style.flexDirection = FlexDirection.Row;
                line.style.alignItems = Align.Center;

                var shown = row.Shown;
                var text = row.Statistic.Name + "  (" + EntityStatisticsView.Numbers(shown) + ")  —  " + Describe(row);
                var title = new Label(text);
                title.style.flexGrow = 1;
                line.Add(title);

                var captured = row;
                switch (row.State) {
                    case StatisticSetState.Inherited:
                        line.Add(new Button(() => Apply(() => StatisticSetLayers.Override(set, captured.Inherited))) { text = "Override" });
                        break;
                    case StatisticSetState.Overridden:
                        line.Add(new Button(() => Apply(() => StatisticSetLayers.RevertToParent(set, captured.Own))) { text = "Revert to parent" });
                        break;
                }
                box.Add(line);
            }
            return box;
        }

        private static string Describe(StatisticSetRow row) {
            switch (row.State) {
                case StatisticSetState.Inherited: return "inherited from " + (row.Origin != null ? row.Origin.Name : "the parent");
                case StatisticSetState.Overridden: return "overridden here (edit it in Entries below)";
                default: return "own";
            }
        }

        private static VisualElement CreateValidation(StatisticSetDefinition set) {
            var issues = new List<ValidationIssue>();
            set.Validate(issues);
            var box = new VisualElement();
            foreach (var issue in issues) {
                box.Add(new HelpBox(issue.Message, issue.Severity == ValidationSeverity.Error ? HelpBoxMessageType.Error : HelpBoxMessageType.Warning));
            }
            return box;
        }
    }
}
