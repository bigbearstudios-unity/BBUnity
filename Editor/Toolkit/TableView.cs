using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Toolkit {

    /// <summary>One column of a <see cref="TableView"/>: a title and a fixed width, or 0 to share the remaining width.</summary>
    internal readonly struct TableColumn {

        public readonly string Title;
        public readonly float Width;

        public TableColumn(string title, float width = 0f) {
            Title = title;
            Width = width;
        }
    }

    /// <summary>
    /// A small read-only table for the editor windows: a header row, then one line per row, each cell a text or a ready-made element
    /// (a Ping button). It only lays things out; the window decides what the rows are. An empty table shows its empty text.
    /// </summary>
    internal sealed class TableView : VisualElement {

        private readonly TableColumn[] _columns;
        private readonly VisualElement _rows = new VisualElement();
        private readonly Label _empty = new Label();
        private int _count;

        public TableView(string emptyText, params TableColumn[] columns) {
            _columns = columns;

            var header = CreateLine();
            header.style.backgroundColor = new Color(0.5f, 0.5f, 0.5f, 0.2f);
            for (var i = 0; i < columns.Length; i++) {
                var title = new Label(columns[i].Title);
                title.style.unityFontStyleAndWeight = FontStyle.Bold;
                Place(title, columns[i]);
                header.Add(title);
            }
            Add(header);
            Add(_rows);

            _empty.text = emptyText;
            _empty.style.opacity = 0.6f;
            _empty.style.paddingLeft = _empty.style.paddingTop = _empty.style.paddingBottom = 4;
            Add(_empty);

            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 1;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = new Color(0.5f, 0.5f, 0.5f, 0.4f);
            style.marginTop = 2;
            style.marginBottom = 4;
        }

        public int RowCount => _count;

        public void ClearRows() {
            _rows.Clear();
            _count = 0;
            _empty.style.display = DisplayStyle.Flex;
        }

        /// <summary>Adds a row. Each cell is a string or a VisualElement; missing cells are left blank, extra ones are ignored.</summary>
        public void AddRow(params object[] cells) {
            var line = CreateLine();
            if (_count % 2 == 1) line.style.backgroundColor = new Color(0.5f, 0.5f, 0.5f, 0.07f);

            for (var i = 0; i < _columns.Length; i++) {
                var cell = i < cells.Length ? cells[i] : null;
                var element = cell as VisualElement;
                if (element == null) {
                    var label = new Label(cell == null ? string.Empty : cell.ToString());
                    label.style.whiteSpace = WhiteSpace.Normal;
                    element = label;
                }
                Place(element, _columns[i]);
                line.Add(element);
            }
            _rows.Add(line);
            _count++;
            _empty.style.display = DisplayStyle.None;
        }

        /// <summary>Fills the table from a list, replacing what it showed.</summary>
        public void SetRows<T>(IEnumerable<T> items, System.Func<T, object[]> cells) {
            Clear();
            foreach (var item in items) AddRow(cells(item));
        }

        private static VisualElement CreateLine() {
            var line = new VisualElement();
            line.style.flexDirection = FlexDirection.Row;
            line.style.alignItems = Align.Center;
            line.style.paddingLeft = line.style.paddingRight = 4;
            line.style.paddingTop = line.style.paddingBottom = 1;
            return line;
        }

        private static void Place(VisualElement element, TableColumn column) {
            if (column.Width > 0f) {
                element.style.width = column.Width;
                element.style.flexShrink = 0;
            } else {
                element.style.flexGrow = 1;
                element.style.flexBasis = 0;
            }
            element.style.marginRight = 4;
        }
    }
}
