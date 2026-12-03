using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Toolkit {

    /// <summary>
    /// The left-hand list of the definition editor windows (statistics, tags, entities): every asset of a type in the project, grouped
    /// under its folder like a directory view, with a name filter, an optional category filter and a button at the bottom for creating
    /// one. It only lists and selects; what is shown for the selection, and how a new one is made, belongs to the window.
    /// </summary>
    internal sealed class DefinitionListPane<T> : VisualElement where T : ScriptableObject {

        private const string AllCategories = "All";

        private readonly Func<T, string> _label;
        private readonly Func<T, string> _detail;
        private readonly Func<T, string> _category;

        private readonly TextField _search = new TextField();
        private readonly DropdownField _categoryFilter = new DropdownField();
        private readonly VisualElement _list = new VisualElement();
        private readonly Dictionary<T, Button> _entries = new Dictionary<T, Button>();

        private T _selected;

        /// <summary>Raised when the selection changes (and when the selected asset is deleted, with null).</summary>
        public event Action<T> SelectionChanged;

        /// <param name="label">The name shown for an asset.</param>
        /// <param name="detail">A second, dimmer column (the type), or null.</param>
        /// <param name="category">What the category filter groups by (the type), or null for no category filter.</param>
        /// <param name="createText">The text of the button under the list.</param>
        /// <param name="create">Called when that button is pressed; the window makes the asset and then calls <see cref="Select"/>.</param>
        public DefinitionListPane(Func<T, string> label, Func<T, string> detail, Func<T, string> category, string createText, Action create) {
            _label = label;
            _detail = detail;
            _category = category;

            style.width = 260;
            style.flexShrink = 0;
            style.paddingLeft = style.paddingRight = style.paddingTop = style.paddingBottom = 6;
            style.borderRightWidth = 1;
            style.borderRightColor = new Color(0f, 0f, 0f, 0.4f);

            _search.tooltip = "Filter by name";
            _search.RegisterValueChangedCallback(_ => RebuildList());
            Add(_search);

            if (category != null) {
                _categoryFilter.tooltip = "Filter by type";
                _categoryFilter.choices = new List<string> { AllCategories };
                _categoryFilter.SetValueWithoutNotify(AllCategories);
                _categoryFilter.RegisterValueChangedCallback(_ => RebuildList());
                Add(_categoryFilter);
            }

            var scroll = new ScrollView();
            scroll.style.flexGrow = 1;
            scroll.Add(_list);
            Add(scroll);

            Add(new Button(create) { text = createText });

            RegisterCallback<AttachToPanelEvent>(_ => { EditorApplication.projectChanged += Reload; Reload(); });
            RegisterCallback<DetachFromPanelEvent>(_ => EditorApplication.projectChanged -= Reload);
        }

        public T Selected => _selected;

        public string SelectedGuid => _selected != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(_selected)) : string.Empty;

        /// <summary>Every asset of the type, found in the project.</summary>
        public static List<T> FindAll() {
            return AssetDatabase.FindAssets("t:" + typeof(T).Name)
                .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(asset => asset != null)
                .ToList();
        }

        /// <summary>The folder a new asset of this type should default to: where the existing ones are.</summary>
        public static string DefaultFolder() {
            var first = FindAll().FirstOrDefault();
            if (first == null) return "Assets";
            var folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(first));
            return string.IsNullOrEmpty(folder) ? "Assets" : folder.Replace('\\', '/');
        }

        public void SelectByGuid(string guid) {
            if (string.IsNullOrEmpty(guid)) return;
            var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
            if (asset != null) Select(asset);
        }

        public void Select(T asset) {
            _selected = asset;
            RebuildList();
            SelectionChanged?.Invoke(_selected);
        }

        /// <summary>Reads the project again. The selection stays if the asset still exists; otherwise the first one is selected.</summary>
        public void Reload() {
            var all = FindAll();
            var changed = false;
            if (_selected == null || !all.Contains(_selected)) {
                _selected = all.OrderBy(asset => _label(asset), StringComparer.OrdinalIgnoreCase).FirstOrDefault();
                changed = true;
            }
            RebuildList();
            if (changed) SelectionChanged?.Invoke(_selected);
        }

        private void RebuildList() {
            _list.Clear();
            _entries.Clear();

            var all = FindAll();
            if (_category != null) RefreshCategories(all);

            var filter = _search.value?.Trim() ?? string.Empty;
            var category = _category != null ? _categoryFilter.value : AllCategories;

            var shown = all
                .Where(asset => filter.Length == 0 || _label(asset).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                .Where(asset => category == AllCategories || _category(asset) == category)
                .OrderBy(asset => FolderOf(asset), StringComparer.OrdinalIgnoreCase)
                .ThenBy(asset => _label(asset), StringComparer.OrdinalIgnoreCase);

            string currentFolder = null;
            foreach (var asset in shown) {
                var folder = FolderOf(asset);
                if (folder != currentFolder) {
                    var header = new Label(folder);
                    header.style.unityFontStyleAndWeight = FontStyle.Bold;
                    header.style.marginTop = 6;
                    header.style.opacity = 0.7f;
                    _list.Add(header);
                    currentFolder = folder;
                }
                _list.Add(CreateEntry(asset));
            }
            if (_entries.Count == 0) {
                var none = new Label("Nothing found.");
                none.style.opacity = 0.6f;
                _list.Add(none);
            }
        }

        // The choices are the types that exist, so the filter never offers one that finds nothing.
        private void RefreshCategories(List<T> all) {
            var choices = new List<string> { AllCategories };
            choices.AddRange(all.Select(_category).Distinct().OrderBy(name => name, StringComparer.OrdinalIgnoreCase));
            _categoryFilter.choices = choices;
            if (!choices.Contains(_categoryFilter.value)) _categoryFilter.SetValueWithoutNotify(AllCategories);
        }

        private static string FolderOf(T asset) {
            var folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(asset));
            return string.IsNullOrEmpty(folder) ? string.Empty : folder.Replace('\\', '/');
        }

        private Button CreateEntry(T asset) {
            var captured = asset;
            var button = new Button(() => Select(captured));
            button.style.flexDirection = FlexDirection.Row;
            button.style.alignItems = Align.Center;
            if (asset == _selected) button.style.unityFontStyleAndWeight = FontStyle.Bold;

            var name = new Label(_label(asset));
            name.style.flexGrow = 1;
            name.style.unityTextAlign = TextAnchor.MiddleLeft;
            button.Add(name);

            if (_detail != null) {
                var detail = new Label(_detail(asset));
                detail.style.opacity = 0.6f;
                button.Add(detail);
            }
            _entries[asset] = button;
            return button;
        }
    }
}
