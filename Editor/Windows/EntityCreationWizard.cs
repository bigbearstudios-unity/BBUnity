using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Windows {

    /// <summary>
    /// The Entity Creation Wizard, opened by Create Entity in the Entity Editor. It is only the window for now: the steps (kind of entity,
    /// statistics, capabilities, prefab) arrive as the systems they set up do.
    /// </summary>
    public class EntityCreationWizard : EditorWindow {

        internal static void Open() {
            var window = GetWindow<EntityCreationWizard>(true, "Entity Creation Wizard");
            window.minSize = new Vector2(420, 260);
        }

        public void CreateGUI() {
            var root = rootVisualElement;
            root.style.paddingLeft = root.style.paddingRight = root.style.paddingTop = 10;

            var title = new Label("Entity Creation Wizard");
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.fontSize = 16;
            root.Add(title);
            root.Add(new HelpBox("The wizard has no steps yet. They will be added as the systems an entity is made from are built.", HelpBoxMessageType.Info));
        }
    }
}
