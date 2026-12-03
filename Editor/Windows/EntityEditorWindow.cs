using BBUnity.Editor.Statistics;
using BBUnity.Editor.Toolkit;
using BBUnity.Entities.Building;
using BBUnity.Statistics;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Windows {

    /// <summary>
    /// The Entity Editor: every entity definition listed on the left (filterable by type, with Create Entity at the bottom, which opens the
    /// Entity Creation Wizard), and the selected entity on the right as a row of tabs that each show one part of it. The first tab is
    /// Statistics: the statistic set the entity uses and every statistic it ends up with. More tabs are added as the entity's systems are.
    /// </summary>
    public class EntityEditorWindow : EditorWindow {

        [SerializeField] private string _selected;
        [SerializeField] private int _tab;

        private DefinitionListPane<EntityDefinition> _list;
        private TabbedPanel<EntityDefinition> _tabs;
        private VisualElement _empty;

        [MenuItem("BBUnity/Windows/Entity Editor")]
        private static void Open() {
            GetWindow<EntityEditorWindow>("Entity Editor");
        }

        public void CreateGUI() {
            var root = rootVisualElement;
            root.style.flexDirection = FlexDirection.Row;

            _list = new DefinitionListPane<EntityDefinition>(
                entity => entity.Name,
                entity => TypeLabel(entity),
                entity => TypeLabel(entity),
                "+ Create Entity",
                EntityCreationWizard.Open);
            _list.SelectionChanged += OnSelectionChanged;

            var right = new VisualElement();
            right.style.flexGrow = 1;
            _tabs = new TabbedPanel<EntityDefinition>();
            _tabs.AddTab("Statistics", BuildStatisticsTab);
            _tabs.TabChanged += index => _tab = index;
            _empty = new HelpBox("There are no entities yet. Use + Create Entity to make one.", HelpBoxMessageType.Info);
            right.Add(_tabs);
            right.Add(_empty);
            root.Add(_list);
            root.Add(right);

            _tabs.OpenWithoutNotify(_tab);
            _list.SelectByGuid(_selected);
        }

        private static string TypeLabel(EntityDefinition entity) {
            return ObjectNames.NicifyVariableName(entity.GetType().Name.Replace("Definition", string.Empty));
        }

        private void OnSelectionChanged(EntityDefinition entity) {
            _selected = _list.SelectedGuid;
            InspectorElements.SetVisible(_tabs, entity != null);
            InspectorElements.SetVisible(_empty, entity == null);
            _tabs.Show(entity);
        }

        // ---- tabs ----

        // For now this prints what the entity's statistics are; it grows as the statistics editor does.
        private static VisualElement BuildStatisticsTab(EntityDefinition entity) {
            var root = new VisualElement();

            var set = InspectorElements.CreateFieldBox();
            set.Add(InspectorElements.CreateHeading("Statistic Set"));
            if (entity.StatisticSet == null) {
                set.Add(new HelpBox("This entity has no statistic set, so it has no statistics.", HelpBoxMessageType.Info));
            } else {
                var chain = entity.StatisticSet.Name;
                var visited = 0;
                for (var parent = entity.StatisticSet.Parent; parent != null && visited++ < 8; parent = parent.Parent) chain += "  <  " + parent.Name;
                set.Add(new Label("Set: " + chain));
                set.Add(new Button(() => Selection.activeObject = entity.StatisticSet) { text = "Edit Statistic Set" });
            }
            root.Add(set);

            root.Add(InspectorElements.CreateHeading("Statistics this entity gets"));
            var table = new TableView("No statistics.",
                new TableColumn("Statistic", 140), new TableColumn("Kind", 70), new TableColumn("Numbers", 110), new TableColumn("From", 140), new TableColumn("Replaced items"), new TableColumn(string.Empty, 50));
            foreach (var row in EntityStatisticsView.Build(entity)) {
                table.AddRow(
                    row.Statistic.Name,
                    row.Kind,
                    row.Numbers,
                    row.Origin != null ? row.Origin.Name : "?",
                    row.ReplacedItems.Count == 0 ? "-" : string.Join(", ", row.ReplacedItems),
                    StatisticsEditorWindow.PingButton(row.Statistic));
            }
            root.Add(table);

            foreach (var row in EntityStatisticsView.Build(entity)) {
                foreach (var problem in row.Problems) root.Add(new HelpBox(row.Statistic.Name + ": " + problem, HelpBoxMessageType.Warning));
            }
            return root;
        }
    }
}
