using BBUnity.Composition;
using BBUnity.Editor.Toolkit;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Composition {

    /// <summary>
    /// The inspector of every traited definition (items, entities, statistics): the default fields, and, when the definition has a
    /// parent, a "Resolved traits" panel above them. The panel lists every trait the definition ends up with as inherited,
    /// overridden or own, with "Override" on an inherited trait, "Revert to parent" on an overridden one and "Remove" or "Restore" for
    /// an inherited one. An override is a copy of the parent's trait with its id, edited in the Traits list like any other. Ids are
    /// never shown or typed.
    /// </summary>
    [CustomEditor(typeof(TraitedDefinition), editorForChildClasses: true)]
    public class TraitedDefinitionEditor : UnityEditor.Editor {

        private VisualElement _root;

        public override VisualElement CreateInspectorGUI() {
            _root = new VisualElement();
            Populate();
            return _root;
        }

        private void Populate() {
            _root.Clear();
            var definition = (TraitedDefinition)target;
            BuildBody(_root, definition);
            _root.Bind(serializedObject);
            AddAfterFields(_root, definition);
        }

        /// <summary>Fields drawn in a section of their own, so the settings box leaves them out. A kind of definition adds the ones it places itself.</summary>
        protected virtual string[] PlacedFields => new[] { "m_Script", "_parent", "_traits" };

        /// <summary>The heading over the definition's own fields.</summary>
        protected virtual string SettingsHeading(TraitedDefinition definition) {
            return ObjectNames.NicifyVariableName(definition.GetType().Name.Replace("Definition", ""));
        }

        /// <summary>
        /// The inspector's content, top to bottom: the definition's own fields in a box, its parent (with the resolved-traits panel when
        /// it has one), the traits as cards, then whatever <see cref="AddSections"/> adds.
        /// </summary>
        protected virtual void BuildBody(VisualElement root, TraitedDefinition definition) {
            root.Add(InspectorElements.CreateHeading(SettingsHeading(definition)));
            var settings = InspectorElements.CreateFieldBox();
            settings.Add(InspectorElements.CreateDefault(serializedObject, PlacedFields));
            root.Add(settings);

            root.Add(InspectorElements.CreateHeading("Inheritance"));
            var inheritance = InspectorElements.CreateFieldBox();
            inheritance.Add(new UnityEditor.UIElements.PropertyField(serializedObject.FindProperty("_parent")));
            if (definition.Parent != null) inheritance.Add(CreateLayersPanel(definition));
            root.Add(inheritance);

            root.Add(TraitSection.Create(serializedObject, definition, Redraw));
            AddSections(root, definition);
        }

        /// <summary>Sections below the traits, drawn before the inspector is bound (so they can hold fields). The statistic inspector puts its tags here.</summary>
        protected virtual void AddSections(VisualElement root, TraitedDefinition definition) { }

        /// <summary>Extra content below the fields for a kind of definition (an entity's resolved statistics). It is drawn again after every layer action.</summary>
        protected virtual void AddAfterFields(VisualElement root, TraitedDefinition definition) { }

        /// <summary>Draws the inspector again, for a subclass whose own buttons changed the definition.</summary>
        protected void Redraw() {
            serializedObject.Update();
            Populate();
        }

        // The actions change the definition directly (with Undo), then the whole inspector is drawn again so the Traits list and the panel agree.
        private void Apply(System.Action action) {
            action();
            serializedObject.Update();
            Populate();
        }

        protected VisualElement CreateLayersPanel(TraitedDefinition definition) {
            var box = InspectorElements.CreateBox();
            box.Add(InspectorElements.CreateHeading("Resolved traits (with '" + definition.Parent.name + "')"));

            var rows = TraitLayers.Build(definition);
            if (rows.Count == 0) box.Add(new Label("No traits."));

            foreach (var row in rows) {
                var line = new VisualElement();
                line.style.flexDirection = FlexDirection.Row;
                line.style.alignItems = Align.Center;

                var shown = row.Shown;
                var title = new Label(TypeDropdown.BuildLabel(shown.GetType()) + "  —  " + Describe(row.State));
                title.style.flexGrow = 1;
                if (row.State == TraitLayerState.Removed) title.style.opacity = 0.5f;
                line.Add(title);

                var captured = row;
                switch (row.State) {
                    case TraitLayerState.Inherited:
                        line.Add(new Button(() => Apply(() => TraitLayers.Override(definition, captured.Inherited))) { text = "Override" });
                        line.Add(new Button(() => Apply(() => TraitLayers.RemoveInherited(definition, captured.Inherited))) { text = "Remove" });
                        break;
                    case TraitLayerState.Overridden:
                        line.Add(new Button(() => Apply(() => TraitLayers.RevertToParent(definition, captured.Own))) { text = "Revert to parent" });
                        break;
                    case TraitLayerState.Removed:
                        line.Add(new Button(() => Apply(() => TraitLayers.RestoreInherited(definition, captured.Inherited))) { text = "Restore" });
                        break;
                }
                box.Add(line);
            }
            return box;
        }

        private static string Describe(TraitLayerState state) {
            switch (state) {
                case TraitLayerState.Inherited: return "inherited";
                case TraitLayerState.Overridden: return "overridden here (edit it in Traits below)";
                case TraitLayerState.Removed: return "removed here";
                default: return "own";
            }
        }
    }
}
