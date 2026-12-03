using System;
using BBUnity.Combat;
using BBUnity.Entities;
using UnityEngine;

namespace BBUnity.StatusEffects {

    /// <summary>What a <see cref="TeamPart"/> changes while its effect lasts.</summary>
    public enum TeamChange {

        /// <summary>The entity fights for the team of whoever applied the effect (a charm).</summary>
        JoinApplierTeam,

        /// <summary>The entity fights for a fixed team (a possession, a faction swap).</summary>
        JoinTeam,

        /// <summary>The entity sees a team, or everyone, with a different relation (a fear makes friends hostile) without changing sides.</summary>
        OverrideRelation,
    }

    /// <summary>
    /// A status effect part that changes an entity's team or how it sees others for as long as the effect lasts (a charm, a fear, a
    /// disguise). It registers under the effect's source, so the effect ending puts everything back.
    /// </summary>
    [Serializable]
    public sealed class TeamPart : StatusEffectPart {

        [SerializeField] private TeamChange _change = TeamChange.JoinApplierTeam;

        [SerializeField, Tooltip("Join Team: the team to join. Override Relation: the team the new relation applies to (empty means everyone).")]
        private TeamDefinition _team;

        [SerializeField, Tooltip("Override Relation: how the entity sees them.")]
        private Relation _relation = Relation.Friendly;

        public TeamPart() { }

        public TeamPart(TeamChange change, TeamDefinition team = null, Relation relation = Relation.Friendly) {
            _change = change;
            _team = team;
            _relation = relation;
        }

        protected override StatusEffectPartInstance Create(StatusEffectContext context) { return new Instance(context, this); }

        private sealed class Instance : StatusEffectPartInstance {

            private readonly TeamPart _data;

            public Instance(StatusEffectContext context, TeamPart data) : base(context) { _data = data; }

            public override void OnApplied() {
                var teams = Context.Entity.Teams;
                switch (_data._change) {
                    case TeamChange.JoinApplierTeam:
                        EntityModel applier;
                        if (new EntityRef(Context.Applier).TryGet(Context.Entity.Identities, out applier)) teams.PushTeam(Context.Source, applier.Teams.Team);
                        break;
                    case TeamChange.JoinTeam:
                        teams.PushTeam(Context.Source, _data._team);
                        break;
                    default:
                        teams.AddOverride(Context.Source, new RelationOverride(_data._relation, _data._team));
                        break;
                }
            }

            public override void OnRemoved() {
                Context.Entity.Teams.RemoveTeam(Context.Source);
                Context.Entity.Teams.RemoveOverrides(Context.Source);
            }
        }
    }
}
