using System;
using BBUnity.Composition;
using BBUnity.Editor.Composition;
using BBUnity.Editor.Statistics;
using BBUnity.Editor.Toolkit;
using BBUnity.Entities.Building;
using BBUnity.Statistics;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Entities {

    /// <summary>
    /// The inspector of an entity definition: the layered-traits view and fields every definition has, plus the statistics the entity
    /// ends up with (its set resolved through its parents), the set each came from, the numbers and the behavior items it replaces, and a
    /// button that creates a statistic set for an entity that has none.
    /// </summary>
    [CustomEditor(typeof(EntityDefinition), editorForChildClasses: true)]
    public class EntityDefinitionEditor : TraitedDefinitionEditor {

        protected override void AddAfterFields(VisualElement root, TraitedDefinition definition) {
            var entity = (EntityDefinition)definition;
            var box = InspectorElements.CreateBox();
            box.Add(InspectorElements.CreateHeading("Statistics this entity gets"));

            if (entity.StatisticSet == null) {
                box.Add(new HelpBox("This entity has no statistic set, so it has no statistics.", HelpBoxMessageType.Info));
                box.Add(new Button(() => CreateSet(entity)) { text = "Create Statistic Set" });
                root.Add(box);
                return;
            }

            var rows = EntityStatisticsView.Build(entity);
            if (rows.Count == 0) box.Add(new Label("The set '" + entity.StatisticSet.name + "' lists no statistics."));

            foreach (var row in rows) {
                var text = row.Statistic.Name + "  [" + row.Kind + "]  " + row.Numbers + "  —  from " + (row.Origin != null ? row.Origin.Name : "?");
                var line = new Label(text);
                line.style.whiteSpace = WhiteSpace.Normal;
                box.Add(line);
                foreach (var replaced in row.ReplacedItems) {
                    var detail = new Label("      replaces " + replaced);
                    detail.style.opacity = 0.7f;
                    box.Add(detail);
                }
                foreach (var problem in row.Problems) box.Add(new HelpBox(problem, HelpBoxMessageType.Warning));
            }
            box.Add(new Button(() => Selection.activeObject = entity.StatisticSet) { text = "Edit Statistic Set" });
            root.Add(box);
        }

        private void CreateSet(EntityDefinition entity) {
            var path = AssetDatabase.GetAssetPath(entity);
            var folder = string.IsNullOrEmpty(path) ? "Assets" : System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            var name = entity.Name + " Statistics";
            var set = CreateInstance<StatisticSetDefinition>();
            set.name = name;
            AssetDatabase.CreateAsset(set, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + name + ".asset"));

            var serialized = new SerializedObject(set);
            var nameProperty = serialized.FindProperty("_name");
            if (nameProperty != null) nameProperty.stringValue = name;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Undo.RecordObject(entity, "Create statistic set");
            entity.SetStatisticSet(set);
            EditorUtility.SetDirty(entity);
            AssetDatabase.SaveAssets();
            Redraw();
        }
    }
}
