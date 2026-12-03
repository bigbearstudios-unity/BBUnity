using System;
using System.Collections.Generic;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Toolkit {

    /// <summary>
    /// A row of tab toggles over one content area. A tab is a title and a function that builds its content for whatever the panel was
    /// last given (<see cref="Show"/>), so every tab reads the same selected thing. Only the open tab is built; switching or showing
    /// something else builds it again, so a tab never shows stale data.
    /// </summary>
    internal sealed class TabbedPanel<T> : VisualElement where T : class {

        private readonly List<string> _titles = new List<string>();
        private readonly List<Func<T, VisualElement>> _builders = new List<Func<T, VisualElement>>();
        private readonly List<ToolbarToggle> _toggles = new List<ToolbarToggle>();
        private readonly Toolbar _toolbar = new Toolbar();
        private readonly ScrollView _content = new ScrollView();

        private T _subject;
        private int _selected;

        /// <summary>Raised when another tab is opened, with its index, so a window can remember it.</summary>
        public event Action<int> TabChanged;

        public TabbedPanel() {
            style.flexGrow = 1;
            Add(_toolbar);
            _content.style.flexGrow = 1;
            Add(_content);
        }

        public int SelectedTab => _selected;

        public void AddTab(string title, Func<T, VisualElement> build) {
            var index = _titles.Count;
            _titles.Add(title);
            _builders.Add(build);

            var toggle = new ToolbarToggle { text = title, value = index == _selected };
            toggle.RegisterValueChangedCallback(change => {
                if (change.newValue) Open(index);
                else toggle.SetValueWithoutNotify(true);
            });
            _toggles.Add(toggle);
            _toolbar.Add(toggle);
        }

        /// <summary>Gives every tab a new subject and builds the open one.</summary>
        public void Show(T subject) {
            _subject = subject;
            Rebuild();
        }

        /// <summary>Opens a tab without raising <see cref="TabChanged"/> (restoring the remembered one).</summary>
        public void OpenWithoutNotify(int index) {
            if (index < 0 || index >= _titles.Count) return;
            _selected = index;
            for (var i = 0; i < _toggles.Count; i++) _toggles[i].SetValueWithoutNotify(i == index);
            Rebuild();
        }

        private void Open(int index) {
            _selected = index;
            for (var i = 0; i < _toggles.Count; i++) {
                if (i != index) _toggles[i].SetValueWithoutNotify(false);
            }
            Rebuild();
            TabChanged?.Invoke(index);
        }

        private void Rebuild() {
            _content.Clear();
            if (_subject == null || _selected >= _builders.Count) return;
            var body = _builders[_selected](_subject);
            body.style.paddingLeft = body.style.paddingRight = body.style.paddingTop = 6;
            _content.Add(body);
        }
    }
}
