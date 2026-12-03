using System;
using BBUnity.Composition;
using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>Which team an entity is on.</summary>
    [TraitContract]
    public interface IHasTeam {
        TeamDefinition Team { get; }
    }

    /// <summary>
    /// The entity trait that puts an entity on a team. It is the starting team: a status effect can change it while it lasts (a charm)
    /// through <see cref="Entities.EntityModel.Teams"/>. An entity with no team trait is on no team, which the rules treat as unaffiliated.
    /// </summary>
    [Serializable]
    public sealed class Team : EntityTrait, IHasTeam {

        [SerializeField] private TeamDefinition _team;

        public Team() { }

        public Team(TeamDefinition team) { _team = team; }

        /// <summary>The team (named so, since a member cannot share its class's name).</summary>
        public TeamDefinition Value => _team;

        TeamDefinition IHasTeam.Team => _team;
    }
}
