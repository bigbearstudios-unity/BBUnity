using System.Collections.Generic;
using System.Linq;
using BBUnity.Editor.Statistics;
using BBUnity.Editor.Toolkit;
using BBUnity.Entities.Building;
using BBUnity.Statistics;
using BBUnity.Support.Validation;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Windows {

    /// <summary>
    /// The Statistics Editor: every statistic definition in the project (Health, Poise, Mana) listed by folder on the left, and the
    /// selected one on the right. The basic information is at the top, with what validation says; the behaviors (traits) and tags are
    /// tables below, then where the statistic is used. "Edit all fields" opens the full inspector for anything the page does not show.
    /// </summary>
    public class StatisticsEditorWindow : EditorWindow {

        [SerializeField] private string _selected;

        private DefinitionListPane<StatisticDefinition> _list;
        private VisualElement _details;

        [MenuItem("BBUnity/Windows/Statistics Editor")]
        private static void Open() {
            GetWindow<StatisticsEditorWindow>("Statistics Editor");
        }

        public void CreateGUI() {
            var root = rootVisualElement;
            root.style.flexDirection = FlexDirection.Row;

            _list = new DefinitionListPane<StatisticDefinition>(
                statistic => statistic.Name,
                statistic => statistic is ResourceStatisticDefinition ? "Resource" : "Value",
                null,
                "+ Create Statistic",
                CreateStatistic);
            _list.SelectionChanged += OnSelectionChanged;

            var scroll = new ScrollView();
            scroll.style.flexGrow = 1;
            scroll.style.paddingLeft = scroll.style.paddingRight = scroll.style.paddingTop = 6;
            _details = new VisualElement();
            scroll.Add(_details);
            root.Add(_list);
            root.Add(scroll);

            _list.SelectByGuid(_selected);
        }

        private void OnSelectionChanged(StatisticDefinition statistic) {
            _selected = _list.SelectedGuid;
            ShowDetails(statistic);
        }

        // The save dialog picks the folder and the name; the kind is chosen first because it decides the asset's type.
        private void CreateStatistic() {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Resource Statistic (Health, Poise: a current value up to a maximum)"), false, () => Create(typeof(ResourceStatisticDefinition)));
            menu.AddItem(new GUIContent("Value Statistic (Strength, Armor: a single number)"), false, () => Create(typeof(ValueStatisticDefinition)));
            menu.ShowAsContext();
        }

        private void Create(System.Type type) {
            var statistic = DefinitionActions.Create<StatisticDefinition>(type, "Create Statistic", DefinitionListPane<StatisticDefinition>.DefaultFolder());
            if (statistic != null) _list.Select(statistic);
        }

        // ---- details ----

        private void ShowDetails(StatisticDefinition statistic) {
            _details.Clear();
            if (statistic == null) {
                _details.Add(new HelpBox("There are no statistics yet. Use + Create Statistic to make one.", HelpBoxMessageType.Info));
                return;
            }

            var serialized = new SerializedObject(statistic);
            _details.Add(DefinitionActions.CreateHeader(statistic, "Statistic", changed => {
                if (changed == null) _list.Reload();
                else _list.Select((StatisticDefinition)changed);
            }));

            var info = BuildBasicInformation(statistic, serialized);
            _details.Add(info);

            var behaviors = new TableView("This statistic has no behaviors.", new TableColumn("Behavior"), new TableColumn("From", 140));
            var tags = new TableView("This statistic has no tags.", new TableColumn("Tag"), new TableColumn("Parent", 160), new TableColumn(string.Empty, 50));
            var usedBy = new TableView("Nothing uses this statistic yet.", new TableColumn("Type", 110), new TableColumn("Name"), new TableColumn(string.Empty, 50));
            var validation = new VisualElement();

            _details.Add(InspectorElements.CreateHeading("Behaviors"));
            _details.Add(behaviors);
            _details.Add(InspectorElements.CreateHeading("Tags"));
            _details.Add(tags);
            _details.Add(InspectorElements.CreateHeading("Used by"));
            _details.Add(usedBy);

            var all = new Foldout { text = "Edit all fields", value = false };
            all.Add(new InspectorElement(serialized));
            _details.Add(all);

            _details.Bind(serialized);
            Refresh(statistic, behaviors, tags, usedBy, validation);
            info.Insert(0, validation);

            // Editing a field, a behavior or a tag changes the tables, so they are filled again.
            _details.TrackSerializedObjectValue(serialized, _ => Refresh(statistic, behaviors, tags, usedBy, validation));
        }

        private static VisualElement BuildBasicInformation(StatisticDefinition statistic, SerializedObject serialized) {
            var box = InspectorElements.CreateFieldBox();
            box.Add(InspectorElements.CreateHeading("Basic information"));

            var kind = new TextField("Kind") { value = statistic is ResourceStatisticDefinition ? "Resource (a current value up to a maximum)" : "Value (a single number)" };
            kind.SetEnabled(false);
            box.Add(kind);

            AddField(box, serialized, "_name");
            AddField(box, serialized, "_numberKind");
            if (statistic is ResourceStatisticDefinition) {
                AddField(box, serialized, "_minimum");
                AddField(box, serialized, "_baseMaximum");
                AddField(box, serialized, "_reset");
                AddField(box, serialized, "_onMaximumChange");
            } else {
                AddField(box, serialized, "_baseValue");
            }
            AddField(box, serialized, "_persistBase");
            AddField(box, serialized, "_parent");
            return box;
        }

        private static void AddField(VisualElement box, SerializedObject serialized, string name) {
            var property = serialized.FindProperty(name);
            if (property != null) box.Add(new PropertyField(property));
        }

        private static void Refresh(StatisticDefinition statistic, TableView behaviors, TableView tags, TableView usedBy, VisualElement validation) {
            validation.Clear();
            var issues = new List<ValidationIssue>();
            statistic.Validate(issues);
            foreach (var issue in issues) {
                validation.Add(new HelpBox(issue.Message, issue.Severity == ValidationSeverity.Error ? HelpBoxMessageType.Error : HelpBoxMessageType.Warning));
            }

            statistic.InvalidateTraitCache();
            var own = new HashSet<BBUnity.Composition.Trait>(statistic.OwnTraits.Where(trait => trait != null));
            behaviors.SetRows(statistic.Traits.Where(trait => trait != null), trait => new object[] {
                TypeDropdown.BuildLabel(trait.GetType()),
                own.Contains(trait) ? "this statistic" : "parent '" + (statistic.Parent != null ? statistic.Parent.name : "?") + "'"
            });

            tags.SetRows(statistic.Tags.Tags.Where(tag => tag != null), tag => new object[] {
                tag.Name,
                tag.Parent != null ? tag.Parent.Name : "-",
                PingButton(tag)
            });

            var rows = new List<object[]>();
            foreach (var set in StatisticUsage.SetsListing(statistic, DefinitionListPane<StatisticSetDefinition>.FindAll())) {
                rows.Add(new object[] { "Statistic Set", set.Name, PingButton(set) });
            }
            foreach (var entity in StatisticUsage.EntitiesWith(statistic, DefinitionListPane<EntityDefinition>.FindAll())) {
                rows.Add(new object[] { "Entity", entity.Name, PingButton(entity) });
            }
            usedBy.SetRows(rows, row => row);
        }

        internal static Button PingButton(UnityEngine.Object asset) {
            return new Button(() => { Selection.activeObject = asset; EditorGUIUtility.PingObject(asset); }) { text = "Ping" };
        }
    }
}
