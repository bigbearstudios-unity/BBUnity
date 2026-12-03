using System;
using System.Collections.Generic;
using BBUnity.Combat.Delivery;
using BBUnity.Entities;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Combat.Targeting {

    /// <summary>Which relations a seeker may target.</summary>
    [Flags]
    public enum TargetRelations {
        None = 0,
        Hostile = 1,
        Neutral = 2,
        Friendly = 4,
        /// <summary>The seeker itself (a heal on oneself).</summary>
        Self = 8,
        Any = Hostile | Neutral | Friendly | Self
    }

    /// <summary>Who may be a candidate at all: their relation to the seeker, their tags, how far, and whether something stands between.</summary>
    [Serializable]
    public sealed class CandidateFilter {

        [SerializeField, Tooltip("Whose relation to the seeker (from the team rules) allows a pick. Hostile is enemies.")] private TargetRelations _relations = TargetRelations.Hostile;
        [SerializeField, Tooltip("Tags the candidate must (or must not) have: not Dead, not Cloaked.")] private TagQuery _tags;
        [SerializeField, Min(0f), Tooltip("New targets are only picked within this distance, in units.")] private float _range = 12f;
        [SerializeField, Tooltip("A candidate behind cover is ruled out.")] private bool _requireLineOfSight;
        [SerializeField, Tooltip("What blocks a view: the ground and walls, not the hurtboxes.")] private LayerMask _blockers;

        public CandidateFilter() { }

        public CandidateFilter(TargetRelations relations, float range, bool requireLineOfSight = false, LayerMask blockers = default, TagQuery tags = default) {
            _relations = relations;
            _range = range;
            _requireLineOfSight = requireLineOfSight;
            _blockers = blockers;
            _tags = tags;
        }

        public TargetRelations Relations => _relations;
        public TagQuery Tags => _tags;
        public float Range => _range;
        public bool RequireLineOfSight => _requireLineOfSight;
        public LayerMask Blockers => _blockers;

        public bool Allows(Relation relation) {
            switch (relation) {
                case Relation.Hostile: return (_relations & TargetRelations.Hostile) != 0;
                case Relation.Neutral: return (_relations & TargetRelations.Neutral) != 0;
                case Relation.Friendly: return (_relations & TargetRelations.Friendly) != 0;
                default: return (_relations & TargetRelations.Self) != 0;
            }
        }
    }

    /// <summary>
    /// Finds the entities a seeker may target: everything with a body within reach, nearest first, cut by the filter (relation, tags, line of sight)
    /// and by what the seeker can perceive. It keeps its buffers, so one per controller costs nothing per search. It also remembers which
    /// candidates cover hid, so a held target that was lost can be told why.
    /// </summary>
    public sealed class TargetGatherer {

        private readonly List<EntityModel> _found = new List<EntityModel>();
        private readonly List<EntityModel> _blocked = new List<EntityModel>();

        /// <summary>The entities the last <see cref="Gather"/> ruled out only because something stands between.</summary>
        public IReadOnlyCollection<EntityModel> Blocked => _blocked;

        /// <summary>Fills <paramref name="results"/> (cleared first) with the candidates within <paramref name="range"/> of the seeker, nearest first.</summary>
        public void Gather(GameSession session, TargetingContext context, CandidateFilter filter, float range, ICandidateVisibility visibility, List<TargetCandidate> results) {
            results.Clear();
            _found.Clear();
            _blocked.Clear();
            var self = context.Self;
            if (session == null || self == null) return;

            session.Entities.FindInRadius(new Vector3(context.Origin.x, context.Origin.y, 0f), range, filter.Tags, _found);
            var relations = CombatRelations.For(session);
            var cover = new QueryFilter(filter.Blockers, false, null);
            var sight = DeliveryBuffers.Rent();
            try {
                for (var i = 0; i < _found.Count; i++) {
                    var model = _found[i];
                    if (model == null || !model.IsAlive || model.View == null) continue;

                    var relation = model == self ? Relation.Self : relations.GetRelation(self, model);
                    if (!filter.Allows(relation)) continue;
                    if (visibility != null && model != self && !visibility.CanSee(self, model)) continue;

                    Vector2 position = model.View.transform.position;
                    if (filter.RequireLineOfSight && model != self && IsCovered(session.Spatial, context.Origin, position, cover, sight)) {
                        _blocked.Add(model);
                        continue;
                    }
                    var distance = Vector2.Distance(context.Origin, position);
                    results.Add(new TargetCandidate(model, position, distance, TargetingContext.AngleBetween(context.Aim, context.Origin, position), relation));
                }
            } finally {
                DeliveryBuffers.Return(sight);
            }
        }

        private static bool IsCovered(ISpatialQuery spatial, Vector2 from, Vector2 to, in QueryFilter cover, SpatialHit[] buffer) {
            var along = to - from;
            var distance = along.magnitude;
            if (distance <= 0.001f) return false;
            return spatial.Sweep(SpatialShape.Circle(from, 0f), along / distance, distance - 0.001f, cover, buffer) > 0;
        }
    }
}
