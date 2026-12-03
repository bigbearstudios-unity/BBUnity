using System;
using System.Collections.Generic;
using BBUnity.Identity;

namespace BBUnity.Combat {

    /// <summary>
    /// A replacement of how one entity sees another, held for as long as its source (a status effect) lasts. It matches another entity
    /// by id, by that entity's team, or (both left empty) every entity. Used by the override step of the relation chain: a charm makes a
    /// hostile team friendly, a fear makes a friendly one hostile.
    /// </summary>
    public readonly struct RelationOverride {

        public RelationOverride(Relation relation, TeamDefinition otherTeam = null, UniqueId otherEntity = default) {
            Relation = relation;
            OtherTeam = otherTeam;
            OtherEntity = otherEntity;
        }

        public Relation Relation { get; }

        /// <summary>Applies to entities on this team, or to any team when null (and no entity is named).</summary>
        public TeamDefinition OtherTeam { get; }

        /// <summary>Applies to this one entity when valid.</summary>
        public UniqueId OtherEntity { get; }

        public bool Matches(Entities.EntityModel other) {
            if (OtherEntity.IsValid) return other.Id == OtherEntity;
            return OtherTeam == null || other.Teams.Team == OtherTeam;
        }
    }

    /// <summary>
    /// The team an entity is on, on its <see cref="Entities.EntityModel"/>. It starts as the team of the entity's <see cref="Team"/> trait.
    /// A status effect can put the entity on another team while it lasts (<see cref="PushTeam"/>; the newest push wins and the original
    /// comes back when the last one is removed) and can change how it sees others (<see cref="AddOverride"/>). Everything is removed by
    /// source, so an effect ending undoes exactly what it did.
    /// </summary>
    public sealed class TeamState {

        private struct Pushed {
            public UniqueId Source;
            public TeamDefinition Team;
        }

        private struct Held {
            public UniqueId Source;
            public RelationOverride Override;
        }

        private readonly TeamDefinition _original;
        private readonly List<Pushed> _pushed = new List<Pushed>();
        private readonly List<Held> _overrides = new List<Held>();

        public TeamState(TeamDefinition original = null) {
            _original = original;
        }

        /// <summary>Raised with the new effective team when it changes.</summary>
        public event Action<TeamDefinition> Changed;

        /// <summary>The team the entity started on, or null.</summary>
        public TeamDefinition OriginalTeam => _original;

        /// <summary>The team the entity is on now, or null when it is on none.</summary>
        public TeamDefinition Team => _pushed.Count > 0 ? _pushed[_pushed.Count - 1].Team : _original;

        public bool IsOverridden => _pushed.Count > 0;

        public int OverrideCount => _overrides.Count;

        /// <summary>Puts the entity on <paramref name="team"/> on behalf of <paramref name="source"/>. A source holds one push; pushing again replaces it.</summary>
        public void PushTeam(UniqueId source, TeamDefinition team) {
            var before = Team;
            _pushed.RemoveAll(entry => entry.Source == source);
            _pushed.Add(new Pushed { Source = source, Team = team });
            if (Team != before) Changed?.Invoke(Team);
        }

        /// <summary>Takes back what <paramref name="source"/> pushed. False when it pushed nothing.</summary>
        public bool RemoveTeam(UniqueId source) {
            var before = Team;
            var removed = _pushed.RemoveAll(entry => entry.Source == source) > 0;
            if (removed && Team != before) Changed?.Invoke(Team);
            return removed;
        }

        public void AddOverride(UniqueId source, RelationOverride relationOverride) {
            _overrides.Add(new Held { Source = source, Override = relationOverride });
        }

        /// <summary>Removes every override <paramref name="source"/> added. Returns how many went.</summary>
        public int RemoveOverrides(UniqueId source) {
            return _overrides.RemoveAll(entry => entry.Source == source);
        }

        /// <summary>The relation the newest matching override gives toward <paramref name="other"/>, if any.</summary>
        public bool TryGetOverride(Entities.EntityModel other, out Relation relation) {
            for (var i = _overrides.Count - 1; i >= 0; i--) {
                if (!_overrides[i].Override.Matches(other)) continue;
                relation = _overrides[i].Override.Relation;
                return true;
            }
            relation = Relation.Neutral;
            return false;
        }

        public void Clear() {
            _pushed.Clear();
            _overrides.Clear();
        }
    }
}
