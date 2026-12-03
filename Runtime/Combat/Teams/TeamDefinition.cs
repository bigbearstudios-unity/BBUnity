using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>
    /// A side that entities fight for (Player, Undead, Wildlife, Neutral, Environment for traps and hazards). A team is only an identity:
    /// how two teams stand toward each other is in the <see cref="TeamRulesDefinition"/>. An entity gets its team from the
    /// <see cref="Team"/> trait.
    /// </summary>
    [CreateAssetMenu(fileName = "Team_", menuName = "BBUnity/Combat/Team Definition")]
    public sealed class TeamDefinition : NamedDefinition {

        [SerializeField, TextArea, Tooltip("Optional note on what this team is for.")]
        private string _description;

        public string Description => _description;
    }
}
