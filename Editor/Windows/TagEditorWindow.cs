using System.Collections.Generic;
using System.Linq;
using BBUnity.Editor.Tags;
using BBUnity.Editor.Toolkit;
using BBUnity.Tags;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Windows {

    /// <summary>
    /// The Tag Editor: every tag in the project on the left, with Create Tag at the bottom (the save dialog picks the folder and the
    /// name), and the selected tag on the right: its name, description and parent, and a References table of every asset that uses it,
    /// which can be filtered by the kind of owner (Statistic, Entity, Status Effect, Weapon...). The kinds offered are the ones that
    /// actually use the tag. Only assets are searched; tags on scene objects and prefabs are not listed yet.
    /// </summary>
    public class TagEditorWindow : EditorWindow {

        private const string AllOwners = "All";

        [SerializeField] private string _selected;
        [SerializeField] private string _ownerFilter = AllOwners;

        private DefinitionListPane<TagDefinition> _list;
        private VisualElement _details;

        private List<TagReference> _references = new List<TagReference>();
        private TableView _referencesTable;
        private DropdownField _ownerDropdown;
        private Label _referenceCount;

        [MenuItem("BBUnity/Windows/Tag Editor")]
        private static void Open() {
            GetWindow<TagEditorWindow>("Tag Editor");
        }

        public void CreateGUI() {
            var root = rootVisualElement;
            root.style.flexDirection = FlexDirection.Row;

            _list = new DefinitionListPane<TagDefinition>(
                tag => tag.Name,
                tag => tag.Parent != null ? tag.Parent.Name : string.Empty,
                null,
                "+ Create Tag",
                CreateTag);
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

        private void OnSelectionChanged(TagDefinition tag) {
            _selected = _list.SelectedGuid;
            ShowDetails(tag);
        }

        private void CreateTag() {
            var tag = DefinitionActions.Create<TagDefinition>(typeof(TagDefinition), "Create Tag", DefinitionListPane<TagDefinition>.DefaultFolder());
            if (tag != null) _list.Select(tag);
        }

        private void ShowDetails(TagDefinition tag) {
            _details.Clear();
            if (tag == null) {
                _details.Add(new HelpBox("There are no tags yet. Use + Create Tag to make one.", HelpBoxMessageType.Info));
                return;
            }

            var serialized = new SerializedObject(tag);
            _details.Add(DefinitionActions.CreateHeader(tag, "Tag", changed => {
                if (changed == null) _list.Reload();
                else _list.Select((TagDefinition)changed);
            }));

            var info = InspectorElements.CreateFieldBox();
            info.Add(InspectorElements.CreateHeading("Tag"));
            foreach (var name in new[] { "_name", "_description", "_parent", "_publishOnBus" }) {
                var property = serialized.FindProperty(name);
                if (property != null) info.Add(new PropertyField(property));
            }
            _details.Add(info);

            _details.Add(InspectorElements.CreateHeading("References"));
            var filter = new VisualElement();
            filter.style.flexDirection = FlexDirection.Row;
            filter.style.alignItems = Align.Center;
            _ownerDropdown = new DropdownField("Owner Type");
            _ownerDropdown.style.flexGrow = 1;
            _ownerDropdown.RegisterValueChangedCallback(change => {
                _ownerFilter = change.newValue;
                FillReferences();
            });
            filter.Add(_ownerDropdown);
            filter.Add(new Button(() => FindReferences(tag)) { text = "Refresh" });
            _details.Add(filter);

            _referenceCount = new Label();
            _referenceCount.style.opacity = 0.7f;
            _details.Add(_referenceCount);

            _referencesTable = new TableView("Nothing uses this tag.", new TableColumn("Owner Type", 120), new TableColumn("Owner"), new TableColumn("Property"), new TableColumn(string.Empty, 50));
            _details.Add(_referencesTable);

            _details.Bind(serialized);
            FindReferences(tag);
        }

        // Searching reads every asset, so it runs when a tag is selected or Refresh is pressed rather than on every change.
        private void FindReferences(TagDefinition tag) {
            var assets = AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(asset => asset != null);
            _references = TagReferences.Find(tag, assets);

            var owners = new List<string> { AllOwners };
            owners.AddRange(TagReferences.OwnerTypes(_references));
            _ownerDropdown.choices = owners;
            if (!owners.Contains(_ownerFilter)) _ownerFilter = AllOwners;
            _ownerDropdown.SetValueWithoutNotify(_ownerFilter);
            FillReferences();
        }

        private void FillReferences() {
            var shown = TagReferences.Filter(_references, _ownerFilter == AllOwners ? null : _ownerFilter);
            _referenceCount.text = shown.Count + " of " + _references.Count + " references";
            _referencesTable.SetRows(shown, reference => new object[] {
                reference.OwnerType,
                reference.Owner.name,
                reference.Property,
                StatisticsEditorWindow.PingButton(reference.Owner)
            });
        }
    }
}
