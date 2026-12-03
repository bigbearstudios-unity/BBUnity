using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Tags {

    /// <summary>
    /// A label that can be put on things and tested for: an attack is <c>Fire</c>, a surface is <c>Flesh</c>, an entity
    /// is <c>Staggered</c>. BBUnity attaches no meaning to any tag; a game creates the ones it cares about and decides what
    /// to do when it sees one. A tag is an asset rather than a string so it can be picked from a list, renamed in one
    /// place and never mistyped. It may name a parent (<c>Fire</c> under <c>Elemental</c>), so testing for the parent is
    /// true for anything carrying the child. Renamed from <c>CombatTagDefinition</c>; the asset keeps its GUID.
    /// </summary>
    [BBUnityMovedFrom(null, null, "CombatTagDefinition")]
    [CreateAssetMenu(fileName = "Tag_", menuName = "BBUnity/Tags/Tag Definition")]
    public class TagDefinition : NamedDefinition {

        [SerializeField, TextArea, Tooltip("Optional note on what this tag is for.")]
        private string _description;

        [SerializeField, Tooltip("Optional. Testing for the parent is true for anything that carries this tag (Fire under Elemental).")]
        private TagDefinition _parent;

        [SerializeField, Tooltip("Publish TagAdded and TagRemoved on the game event bus when this tag appears on or leaves an entity. Leave off for tags nobody outside the entity reacts to (Rolling), so they cost no event; turn on for tags others watch (InCombat, Staggered).")]
        private bool _publishOnBus;

        public string Description => _description;

        public TagDefinition Parent => _parent;

        public bool PublishOnBus => _publishOnBus;

        /// <summary>True if following the parents ever returns to this tag, or the chain is longer than the maximum depth.</summary>
        internal bool IsCyclic() {
            var current = _parent;
            for (var depth = 0; current != null; depth++) {
                if (current == this || depth >= TagRegistry.MaximumDepth) return true;
                current = current._parent;
            }
            return false;
        }

        /// <summary>True if this tag is <paramref name="other"/> or has it among its parents.</summary>
        public bool IsOrDescendsFrom(TagDefinition other) {
            // The loop is bounded so a parent cycle in bad data cannot hang the game.
            var current = this;
            for (var depth = 0; current != null && depth < TagRegistry.MaximumDepth; depth++) {
                if (current == other) return true;
                current = current._parent;
            }
            return false;
        }
    }
}
