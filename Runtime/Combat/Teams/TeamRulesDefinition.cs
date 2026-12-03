using System;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>One pair of teams: how they stand toward each other, and what that means for hits between them.</summary>
    [Serializable]
    public sealed class TeamRelationRow {

        [SerializeField] private TeamDefinition _a;
        [SerializeField] private TeamDefinition _b;
        [SerializeField] private Relation _relation = Relation.Hostile;

        [SerializeField, Tooltip("Whether a hit between these two teams is always allowed or always refused, over the friendly fire settings. Only used when the relation is not Hostile.")]
        private PairPermission _damage = PairPermission.Inherit;

        public TeamRelationRow() { }

        public TeamRelationRow(TeamDefinition a, TeamDefinition b, Relation relation, PairPermission damage = PairPermission.Inherit) {
            _a = a;
            _b = b;
            _relation = relation;
            _damage = damage;
        }

        public TeamDefinition A => _a;
        public TeamDefinition B => _b;
        public Relation Relation => _relation;
        public PairPermission Damage => _damage;
    }

    /// <summary>
    /// The relation matrix between teams: for every pair that is not the default, its relation and whether hits between them are
    /// allowed. There is one for the game (found through <see cref="CombatSettings"/>); a content pack can add another, and the rows are
    /// merged by <see cref="TeamRules"/>. A pair is the same pair in either order.
    /// </summary>
    [CreateAssetMenu(fileName = "TeamRules", menuName = "BBUnity/Combat/Team Rules Definition")]
    public sealed class TeamRulesDefinition : ScriptableObject {

        [SerializeField, Tooltip("The teams the matrix lists, in the order it shows them. A team that appears in a row is listed even if it is missing here.")]
        private List<TeamDefinition> _teams = new List<TeamDefinition>();

        [SerializeField, Tooltip("How two different teams stand when no row says otherwise.")]
        private Relation _differentTeams = Relation.Hostile;

        [SerializeField, Tooltip("How a team stands toward itself when no row says otherwise.")]
        private Relation _sameTeam = Relation.Friendly;

        [SerializeField, Tooltip("How an entity with no team stands toward everyone.")]
        private Relation _unaffiliated = Relation.Neutral;

        [SerializeField, Tooltip("Whether a Neutral entity can be hit. Off protects bystanders.")]
        private bool _neutralsCanBeHit = true;

        [SerializeField] private List<TeamRelationRow> _rows = new List<TeamRelationRow>();

        public IReadOnlyList<TeamDefinition> Teams => _teams;
        public Relation DifferentTeams => _differentTeams;
        public Relation SameTeam => _sameTeam;
        public Relation Unaffiliated => _unaffiliated;
        public bool NeutralsCanBeHit => _neutralsCanBeHit;
        public IReadOnlyList<TeamRelationRow> Rows => _rows;

        public void SetDefaults(Relation differentTeams, Relation sameTeam, Relation unaffiliated, bool neutralsCanBeHit) {
            _differentTeams = differentTeams;
            _sameTeam = sameTeam;
            _unaffiliated = unaffiliated;
            _neutralsCanBeHit = neutralsCanBeHit;
        }

        public void AddTeam(TeamDefinition team) {
            if (team != null && !_teams.Contains(team)) _teams.Add(team);
        }

        public void RemoveTeam(TeamDefinition team) {
            _teams.Remove(team);
        }

        /// <summary>Sets the row for the pair, replacing the one it already has (in either order).</summary>
        public void SetRow(TeamDefinition a, TeamDefinition b, Relation relation, PairPermission damage = PairPermission.Inherit) {
            _rows.RemoveAll(row => (row.A == a && row.B == b) || (row.A == b && row.B == a));
            _rows.Add(new TeamRelationRow(a, b, relation, damage));
            AddTeam(a);
            AddTeam(b);
        }

        public void RemoveRow(TeamDefinition a, TeamDefinition b) {
            _rows.RemoveAll(row => (row.A == a && row.B == b) || (row.A == b && row.B == a));
        }
    }
}
