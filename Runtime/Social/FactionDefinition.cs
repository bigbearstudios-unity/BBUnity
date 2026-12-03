using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Social {

    /// <summary>
    /// A side an entity can belong to (Villagers, Undead, Player's party). For now it is only the identity that the
    /// <see cref="Faction"/> trait and the entity query use; relations between factions and standing arrive with the
    /// Social design.
    /// </summary>
    [CreateAssetMenu(fileName = "Faction_", menuName = "BBUnity/Social/Faction Definition")]
    public class FactionDefinition : NamedDefinition {

        [SerializeField, TextArea, Tooltip("Optional note on what this faction is for.")]
        private string _description;

        public string Description => _description;
    }
}
