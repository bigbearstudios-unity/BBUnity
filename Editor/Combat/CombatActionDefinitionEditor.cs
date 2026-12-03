using UnityEditor;
using UnityEngine.UIElements;

using BBUnity.Combat;
using BBUnity.Composition;
using BBUnity.Editor.Composition;

namespace BBUnity.Editor.Combat {

    /// <summary>
    /// The inspector of a combat action: the shared layout (name, inheritance, traits as cards), plus the de-aliasing pass the old
    /// inspector ran, since a trait's damage entries hold [SerializeReference] magnitudes and Unity's list "+" would otherwise leave
    /// a new entry sharing its predecessor's value (see ManagedReferenceDeduplicator). Applies to a game's subclasses too.
    /// </summary>
    [CustomEditor(typeof(CombatActionDefinition), true)]
    public class CombatActionDefinitionEditor : TraitedDefinitionEditor {

        protected override string SettingsHeading(TraitedDefinition definition) {
            return "Combat action";
        }

        protected override void BuildBody(VisualElement root, TraitedDefinition definition) {
            base.BuildBody(root, definition);
            ManagedReferenceDeduplicator.Track(root, serializedObject, "_traits");
        }
    }
}
