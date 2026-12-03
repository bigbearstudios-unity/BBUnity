using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

using BBUnity.Diagnostics;
using BBUnity.Diagnostics.Console;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Diagnostics.Console {

    /// <summary>
    /// The BBUnity Console: everything logged (through <see cref="BBLog"/> and plain Unity logs) with channel and level
    /// filters, search, duplicate collapsing, an ignore list and copy formatters. It sits beside Unity's Console and
    /// changes nothing about it: an ignored line is hidden here only, and can be shown again.
    /// </summary>
    public sealed class ConsoleWindow : EditorWindow {

        private static readonly Color WarningColor = new Color(0.95f, 0.78f, 0.25f);
        private static readonly Color ErrorColor = new Color(0.95f, 0.38f, 0.35f);
        private static readonly Color MutedColor = new Color(0.62f, 0.62f, 0.62f);

        [SerializeField] private bool _collapse;
        [SerializeField] private bool _showIgnored;
        [SerializeField] private bool _autoScroll = true;
        [SerializeField] private bool _useRegex;
        [SerializeField] private string _search = string.Empty;
        [SerializeField] private bool _showInfo = true;
        [SerializeField] private bool _showWarnings = true;
        [SerializeField] private bool _showErrors = true;
        [SerializeField] private List<string> _hiddenChannels = new List<string>();

        private readonly ConsoleFilter _filter = new ConsoleFilter();
        private readonly List<ConsoleRow> _rows = new List<ConsoleRow>();
        private List<ConsoleEntry> _snapshot = new List<ConsoleEntry>();
        private ConsoleIgnoreRules _rules;
        private int _seenVersion = -1;
        private int _seenRulesRevision = -1;
        private double _lastRebuild;

        private MultiColumnListView _list;
        private TextField _detail;
        private Label _status;
        private ToolbarToggle _infoToggle;
        private ToolbarToggle _warningToggle;
        private ToolbarToggle _errorToggle;

        [MenuItem("BBUnity/Windows/Console")]
        private static void Open() {
            GetWindow<ConsoleWindow>("BBUnity Console");
        }

        private void OnEnable() {
            EditorApplication.update += OnEditorUpdate;
        }

        private void OnDisable() {
            EditorApplication.update -= OnEditorUpdate;
        }

        private void CreateGUI() {
            var root = rootVisualElement;
            root.Clear();
            root.Add(BuildToolbar());

            _list = new MultiColumnListView {
                selectionType = SelectionType.Multiple,
                fixedItemHeight = 18,
                showAlternatingRowBackgrounds = AlternatingRowBackground.All,
                itemsSource = _rows,
            };
            _list.style.flexGrow = 1;
            _list.columns.Add(MakeColumn("count", "", 36, (label, row) => { label.text = row.Count > 1 ? "×" + row.Count : string.Empty; }));
            _list.columns.Add(MakeColumn("time", "Time", 62, (label, row) => { label.text = row.Entry.Time.ToString("0.00", CultureInfo.InvariantCulture); }));
            _list.columns.Add(MakeColumn("level", "Level", 56, (label, row) => { label.text = row.Entry.Level.ToString(); }));
            _list.columns.Add(MakeColumn("channel", "Channel", 96, (label, row) => { label.text = row.Entry.Channel; }));
            var message = MakeColumn("message", "Message", 400, (label, row) => { label.text = FirstLine(row.Entry.Message); });
            message.stretchable = true;
            _list.columns.Add(message);

            _list.selectionChanged += _ => ShowDetail();
            _list.itemsChosen += _ => OpenSourceOfSelection();
            _list.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            _list.AddManipulator(new ContextualMenuManipulator(PopulateRowMenu));

            _detail = new TextField { multiline = true, isReadOnly = true };
            _detail.style.whiteSpace = WhiteSpace.Normal;
            var detailScroll = new ScrollView();
            detailScroll.Add(_detail);

            var split = new TwoPaneSplitView(1, 130, TwoPaneSplitViewOrientation.Vertical);
            split.style.flexGrow = 1;
            split.Add(_list);
            split.Add(detailScroll);
            root.Add(split);

            _status = new Label();
            _status.style.paddingLeft = 6;
            _status.style.color = MutedColor;
            root.Add(_status);

            _seenVersion = -1;
            Rebuild();
        }

        // ---- Toolbar ----------------------------------------------------------------------------------------------

        // Two toolbars, each of which wraps: in a narrow window the controls drop to the next line instead of being squeezed
        // into each other. The first holds the actions and the second the search and the level filters.
        private VisualElement BuildToolbar() {
            var bars = new VisualElement();
            bars.style.flexShrink = 0;

            var actions = WrappingToolbar();
            actions.Add(Fixed(new ToolbarButton(ClearAll) { text = "Clear" }));
            actions.Add(Fixed(Toggle("Clear on Play", ConsoleCapture.ClearOnPlay, value => ConsoleCapture.ClearOnPlay = value)));
            actions.Add(Fixed(Toggle("Collapse", _collapse, value => { _collapse = value; Rebuild(); })));
            actions.Add(Fixed(Toggle("Show ignored", _showIgnored, value => { _showIgnored = value; Rebuild(); })));
            actions.Add(Fixed(Toggle("Auto-scroll", _autoScroll, value => _autoScroll = value)));
            actions.Add(Fixed(new ToolbarButton(ShowChannelMenu) { text = "Channels ▾" }));
            actions.Add(Fixed(new ToolbarButton(ShowCopyMenu) { text = "Copy ▾" }));
            actions.Add(Fixed(new ToolbarButton(OpenRules) { text = "Ignore rules" }));
            bars.Add(actions);

            var filters = WrappingToolbar();
            var search = new ToolbarSearchField { value = _search };
            // It starts at no width and grows into what the other controls leave, so it is the one that gives way. A row only
            // wraps on the starting widths, so a search box that started wide would drop to the next line before it shrank.
            search.style.flexBasis = 0;
            search.style.flexGrow = 1;
            search.style.flexShrink = 1;
            search.style.minWidth = 40;
            search.RegisterValueChangedCallback(change => { _search = change.newValue; Rebuild(); });
            filters.Add(search);
            filters.Add(Fixed(Toggle(".*", _useRegex, value => { _useRegex = value; Rebuild(); }, "Treat the search as a regular expression")));

            _infoToggle = Toggle("0 Info", _showInfo, value => { _showInfo = value; Rebuild(); });
            _warningToggle = Toggle("0 Warnings", _showWarnings, value => { _showWarnings = value; Rebuild(); });
            _errorToggle = Toggle("0 Errors", _showErrors, value => { _showErrors = value; Rebuild(); });
            filters.Add(Fixed(_infoToggle));
            filters.Add(Fixed(_warningToggle));
            filters.Add(Fixed(_errorToggle));
            bars.Add(filters);
            return bars;
        }

        // A plain element dressed as a toolbar, not Unity's Toolbar: that one carries its own fixed height and layout rules, which
        // kept the row from wrapping. This one wraps its children onto more rows, which grow the bar.
        private static VisualElement WrappingToolbar() {
            var bar = new VisualElement();
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.flexWrap = Wrap.Wrap;
            bar.style.flexShrink = 0;
            bar.style.minHeight = 21;
            bar.style.alignItems = Align.Center;
            bar.style.paddingLeft = 2;
            bar.style.paddingRight = 2;
            bar.style.borderBottomWidth = 1;
            var dark = EditorGUIUtility.isProSkin;
            bar.style.backgroundColor = dark ? new Color(0.235f, 0.235f, 0.235f) : new Color(0.8f, 0.8f, 0.8f);
            bar.style.borderBottomColor = dark ? new Color(0.1f, 0.1f, 0.1f) : new Color(0.6f, 0.6f, 0.6f);
            return bar;
        }

        // A control keeps its width: it may not shrink, its text may not clip, and once it has been laid out its width is also
        // its minimum, so wrapping, not squeezing, makes room.
        private static T Fixed<T>(T element) where T : VisualElement {
            element.style.flexShrink = 0;
            element.style.whiteSpace = WhiteSpace.NoWrap;
            // The text inside a toggle or button is its own element, which would otherwise shrink and clip while the button stays wide.
            element.Query<TextElement>().ForEach(text => {
                text.style.flexShrink = 0;
                text.style.overflow = Overflow.Visible;
                text.style.textOverflow = TextOverflow.Clip;
                text.style.whiteSpace = WhiteSpace.NoWrap;
            });
            var locked = false;
            element.RegisterCallback<GeometryChangedEvent>(change => {
                if (locked || change.newRect.width <= 0f) return;
                locked = true;
                element.style.minWidth = change.newRect.width;
            });
            return element;
        }

        private static ToolbarToggle Toggle(string text, bool value, Action<bool> changed, string tooltip = null) {
            var toggle = new ToolbarToggle { text = text, value = value };
            if (tooltip != null) toggle.tooltip = tooltip;
            toggle.RegisterValueChangedCallback(change => changed(change.newValue));
            return toggle;
        }

        private Column MakeColumn(string name, string title, float width, Action<Label, ConsoleRow> bind) {
            return new Column {
                name = name,
                title = title,
                width = width,
                minWidth = 24,
                makeCell = () => {
                    var label = new Label();
                    label.style.unityTextAlign = TextAnchor.MiddleLeft;
                    label.style.overflow = Overflow.Hidden;
                    label.style.textOverflow = TextOverflow.Ellipsis;
                    return label;
                },
                bindCell = (element, index) => {
                    var label = (Label)element;
                    if (index < 0 || index >= _rows.Count) return;
                    var row = _rows[index];
                    bind(label, row);
                    Tint(label, row);
                },
            };
        }

        // ---- Refreshing -------------------------------------------------------------------------------------------

        private void OnEditorUpdate() {
            if (_list == null) return;
            var buffer = ConsoleBuffer.Shared;
            if (buffer.Version == _seenVersion && ConsoleIgnoreRules.Revision == _seenRulesRevision) return;
            if (EditorApplication.timeSinceStartup - _lastRebuild < 0.1) return;
            Rebuild();
        }

        private void Rebuild() {
            if (_list == null) return;
            _lastRebuild = EditorApplication.timeSinceStartup;
            _seenVersion = ConsoleBuffer.Shared.Version;
            _seenRulesRevision = ConsoleIgnoreRules.Revision;
            if (_rules == null) _rules = ConsoleRulesAsset.Load(false);

            _snapshot = ConsoleBuffer.Shared.Snapshot();
            ApplyFilter();
            ConsoleView.Build(_snapshot, _filter, _rules, _showIgnored, _collapse, _rows);

            var info = 0;
            var warnings = 0;
            var errors = 0;
            foreach (var entry in _snapshot) {
                if (_rules != null && _rules.IsIgnored(entry)) continue;
                if (entry.Level >= LogLevel.Error && entry.Level != LogLevel.None) errors++;
                else if (entry.Level == LogLevel.Warning) warnings++;
                else info++;
            }
            _infoToggle.text = info + " Info";
            _warningToggle.text = warnings + " Warnings";
            _errorToggle.text = errors + " Errors";

            _list.RefreshItems();
            if (_autoScroll && _rows.Count > 0) _list.ScrollToItem(-1);

            _status.text = _rows.Count + " shown of " + _snapshot.Count + (_filter.SearchIsInvalid ? "   (the search is not a valid regular expression)" : string.Empty);
            ShowDetail();
        }

        private void ApplyFilter() {
            _filter.ShowInfo = _showInfo;
            _filter.ShowWarnings = _showWarnings;
            _filter.ShowErrors = _showErrors;
            _filter.Search = _search;
            _filter.UseRegex = _useRegex;
            _filter.HiddenChannels.Clear();
            foreach (var channel in _hiddenChannels) _filter.HiddenChannels.Add(channel);
        }

        private void ClearAll() {
            ConsoleBuffer.Shared.Clear();
            Rebuild();
        }

        private void ShowDetail() {
            if (_detail == null) return;
            var selected = SelectedRows();
            if (selected.Count == 0) {
                _detail.value = string.Empty;
                return;
            }
            var entry = selected[0].Entry;
            var text = new StringBuilder();
            text.Append('[').Append(entry.Channel).Append("] ").Append(entry.Level).Append("   ").Append(entry.Time.ToString("0.000", CultureInfo.InvariantCulture)).AppendLine("s");
            if (selected[0].Ignored) text.AppendLine("(hidden by an ignore rule)");
            text.AppendLine().AppendLine(entry.Message);
            if (entry.StackTrace.Length > 0) text.AppendLine().Append(entry.StackTrace.TrimEnd());
            if (selected.Count > 1) text.AppendLine().Append("(" + selected.Count + " lines selected)");
            _detail.SetValueWithoutNotify(text.ToString());
        }

        // ---- Rows -------------------------------------------------------------------------------------------------

        private List<ConsoleRow> SelectedRows() {
            var result = new List<ConsoleRow>();
            if (_list == null) return result;
            var indices = new List<int>(_list.selectedIndices);
            indices.Sort();
            foreach (var index in indices) {
                if (index >= 0 && index < _rows.Count) result.Add(_rows[index]);
            }
            return result;
        }

        private static string FirstLine(string text) {
            var end = text.IndexOf('\n');
            return end < 0 ? text : text.Substring(0, end) + " …";
        }

        private static void Tint(Label label, ConsoleRow row) {
            var level = row.Entry.Level;
            if (level >= LogLevel.Error && level != LogLevel.None) label.style.color = ErrorColor;
            else if (level == LogLevel.Warning) label.style.color = WarningColor;
            else label.style.color = StyleKeyword.Null;
            label.style.opacity = row.Ignored ? 0.45f : 1f;
        }

        // ---- Menus ------------------------------------------------------------------------------------------------

        private void ShowChannelMenu() {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Show all"), false, () => { _hiddenChannels.Clear(); Rebuild(); });
            menu.AddSeparator(string.Empty);
            foreach (var channel in ConsoleView.Channels(_snapshot)) {
                var name = channel;
                var visible = !_hiddenChannels.Contains(name);
                menu.AddItem(new GUIContent(name), visible, () => {
                    if (visible) _hiddenChannels.Add(name); else _hiddenChannels.Remove(name);
                    Rebuild();
                });
            }
            menu.ShowAsContext();
        }

        private void ShowCopyMenu() {
            var menu = new GenericMenu();
            var selectedCount = SelectedRows().Count;
            foreach (var formatter in ConsoleFormatters.All) {
                var captured = formatter;
                menu.AddItem(new GUIContent("Selected (" + selectedCount + ")/" + captured.Name), false, () => Copy(captured, false));
            }
            menu.AddSeparator(string.Empty);
            foreach (var formatter in ConsoleFormatters.All) {
                var captured = formatter;
                menu.AddItem(new GUIContent("All shown (" + _rows.Count + ")/" + captured.Name), false, () => Copy(captured, true));
            }
            menu.ShowAsContext();
        }

        private void PopulateRowMenu(ContextualMenuPopulateEvent evt) {
            var selected = SelectedRows();
            if (selected.Count == 0) return;
            var entry = selected[0].Entry;

            foreach (var formatter in ConsoleFormatters.All) {
                var captured = formatter;
                evt.menu.AppendAction("Copy selected as/" + captured.Name, _ => Copy(captured, false));
            }
            evt.menu.AppendSeparator();

            evt.menu.AppendAction("Ignore/Channel '" + entry.Channel + "'", _ => AddRule(IgnoreRule.ForChannel(entry.Channel)));
            evt.menu.AppendAction("Ignore/Channel '" + entry.Channel + "' at " + entry.Level + " and below", _ => AddRule(IgnoreRule.ForChannelAtLevel(entry.Channel, entry.Level)));
            evt.menu.AppendAction("Ignore/This message", _ => AddRule(IgnoreRule.ForText(FirstLineOnly(entry.Message), entry.Source == ConsoleSource.BBLog ? entry.Channel : string.Empty)));

            var hasSource = StackTraceParser.TryFindSource(entry.StackTrace, out _);
            evt.menu.AppendAction("Open source", _ => OpenSourceOfSelection(), hasSource ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
        }

        private static string FirstLineOnly(string message) {
            var end = message.IndexOf('\n');
            var line = end < 0 ? message : message.Substring(0, end);
            return line.Length > 200 ? line.Substring(0, 200) : line;
        }

        private void AddRule(IgnoreRule rule) {
            ConsoleRulesAsset.Add(rule);
            _rules = ConsoleRulesAsset.Load(false);
            ShowNotification(new GUIContent("Ignoring " + rule.Describe()));
            Rebuild();
        }

        private void OpenRules() {
            var rules = ConsoleRulesAsset.Load(true);
            Selection.activeObject = rules;
            EditorGUIUtility.PingObject(rules);
            _rules = rules;
        }

        // ---- Copy and open ----------------------------------------------------------------------------------------

        private void OnKeyDown(KeyDownEvent evt) {
            if (evt.keyCode == KeyCode.C && (evt.commandKey || evt.ctrlKey)) {
                Copy(ConsoleFormatters.All[0], false);
                evt.StopPropagation();
            }
        }

        private void Copy(IConsoleFormatter formatter, bool allShown) {
            var rows = allShown ? _rows : SelectedRows();
            if (rows.Count == 0) {
                ShowNotification(new GUIContent("Nothing selected"));
                return;
            }
            var text = formatter.Format(ConsoleView.Expand(rows));
            GUIUtility.systemCopyBuffer = text;
            ShowNotification(new GUIContent("Copied " + rows.Count + " line(s) as " + formatter.Name + " (" + text.Length + " characters)"));
        }

        private void OpenSourceOfSelection() {
            var selected = SelectedRows();
            if (selected.Count == 0) return;
            if (!StackTraceParser.TryFindSource(selected[0].Entry.StackTrace, out var frame)) return;
            var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(frame.Path);
            if (asset != null) AssetDatabase.OpenAsset(asset, frame.Line);
        }
    }
}
