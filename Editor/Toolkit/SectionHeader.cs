using System;

using UnityEngine;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Toolkit {

    /// <summary>
    /// The header every list-like section of an inspector uses (Traits, Parts, Tags): a bold title with a count, and an Add button on the
    /// right. Build the card list below it with <see cref="ArrayListElement"/>, and the empty line with <see cref="InspectorElements.CreateHint"/>.
    /// </summary>
    internal class SectionHeader : VisualElement {

        private readonly string _title;
        private readonly Label _heading;

        public Button AddButton { get; }

        public SectionHeader(string title, string addLabel, Action<Button> onAdd) {
            _title = title;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;

            _heading = InspectorElements.CreateHeading(title);
            _heading.style.flexGrow = 1;
            Add(_heading);

            Button add = null;
            add = new Button(() => onAdd(add)) { text = addLabel };
            AddButton = add;
            Add(add);
        }

        /// <summary>Shows the title with how many entries the section holds: "Traits (3)".</summary>
        public void SetCount(int count) {
            _heading.text = _title + " (" + count + ")";
        }
    }
}
