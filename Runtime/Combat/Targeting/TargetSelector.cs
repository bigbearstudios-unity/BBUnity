using System;
using System.Collections.Generic;
using BBUnity.Statistics;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Combat.Targeting {

    /// <summary>
    /// How a seeker ranks the candidates it may pick from: the one selector family for targeting, homing projectiles, an AI's target choice and a
    /// turn-based enemy's pick. A selector scores each candidate (lower is better, or false when the candidate is ruled out); the best score
    /// wins, and ties go to the nearer, then to the lower entity id, so the same inputs always pick the same target. A new way to choose is a new
    /// class.
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class TargetSelector {

        /// <summary>Scores one candidate. False rules it out.</summary>
        public abstract bool TryScore(TargetingContext context, in TargetCandidate candidate, out float score);

        /// <summary>The index of the best candidate, or -1 when none qualifies.</summary>
        public int Choose(TargetingContext context, IReadOnlyList<TargetCandidate> candidates) {
            return Choose(context, candidates, 180f);
        }

        /// <summary>The index of the best candidate within <paramref name="maxAngle"/> degrees of the aim, or -1 when none qualifies.</summary>
        public virtual int Choose(TargetingContext context, IReadOnlyList<TargetCandidate> candidates, float maxAngle) {
            var best = -1;
            var bestScore = 0f;
            for (var i = 0; i < candidates.Count; i++) {
                var candidate = candidates[i];
                float score;
                if (candidate.Distance > context.AcquireRange || candidate.Angle > maxAngle || !TryScore(context, candidate, out score)) continue;
                if (best < 0 || score < bestScore - 1e-5f || (Mathf.Abs(score - bestScore) <= 1e-5f && TargetingContext.Precedes(candidate, candidates[best]))) {
                    best = i;
                    bestScore = score;
                }
            }
            return best;
        }
    }

    /// <summary>The closest.</summary>
    [Serializable]
    public sealed class Nearest : TargetSelector {
        public override bool TryScore(TargetingContext context, in TargetCandidate candidate, out float score) {
            score = candidate.Distance;
            return true;
        }
    }

    /// <summary>The one closest to where the seeker is aiming (the smallest angle), however far.</summary>
    [Serializable]
    public sealed class NearestToAim : TargetSelector {
        public override bool TryScore(TargetingContext context, in TargetCandidate candidate, out float score) {
            score = candidate.Angle;
            return true;
        }
    }

    /// <summary>Only what is inside a cone around the aim; the nearest of those.</summary>
    [Serializable]
    public sealed class InCone : TargetSelector {

        [SerializeField, Range(1f, 180f), Tooltip("Half the width of the cone, in degrees.")] private float _halfAngleDegrees = 45f;

        public InCone() { }

        public InCone(float halfAngleDegrees) { _halfAngleDegrees = halfAngleDegrees; }

        public float HalfAngleDegrees => _halfAngleDegrees;

        public override bool TryScore(TargetingContext context, in TargetCandidate candidate, out float score) {
            score = candidate.Distance;
            return candidate.Angle <= _halfAngleDegrees;
        }
    }

    /// <summary>The one with the lowest share of a resource left (the weakest, by the share of its health). Entities without the statistic are ruled out.</summary>
    [Serializable]
    public sealed class LowestStatistic : TargetSelector {

        [SerializeField] private ResourceStatisticDefinition _statistic;

        public LowestStatistic() { }

        public LowestStatistic(ResourceStatisticDefinition statistic) { _statistic = statistic; }

        public override bool TryScore(TargetingContext context, in TargetCandidate candidate, out float score) {
            score = 0f;
            ResourceStatistic found;
            if (_statistic == null || candidate.Model == null || !candidate.Model.Statistics.TryGet(_statistic, out found)) return false;
            score = found.Fraction;
            return true;
        }
    }

    /// <summary>The one the seeker's threat table ranks highest; the nearest when it has no table.</summary>
    [Serializable]
    public sealed class HighestThreat : TargetSelector {
        public override bool TryScore(TargetingContext context, in TargetCandidate candidate, out float score) {
            score = context.Threat != null ? -context.Threat.ThreatOf(candidate.Model) : candidate.Distance;
            return true;
        }
    }

    /// <summary>Any one of them, from the combat random stream (never <c>UnityEngine.Random</c>).</summary>
    [Serializable]
    public sealed class RandomPick : TargetSelector {

        public override bool TryScore(TargetingContext context, in TargetCandidate candidate, out float score) {
            score = context.Random != null ? context.Random.NextFloat() : 0f;
            return true;
        }
    }

    /// <summary>Those carrying a tag from the list, the earlier tags first (the AI's tag priority). Candidates with none of them are ruled out.</summary>
    [Serializable]
    public sealed class ByTag : TargetSelector {

        [SerializeField, Tooltip("In order of preference. A tag's children count.")] private List<TagDefinition> _tags = new List<TagDefinition>();

        public ByTag() { }

        public ByTag(params TagDefinition[] tags) { _tags = new List<TagDefinition>(tags); }

        public IReadOnlyList<TagDefinition> Tags => _tags;

        public override bool TryScore(TargetingContext context, in TargetCandidate candidate, out float score) {
            score = 0f;
            for (var i = 0; i < _tags.Count; i++) {
                if (_tags[i] == null || !candidate.Model.Tags.Has(_tags[i])) continue;
                score = i;
                return true;
            }
            return false;
        }
    }

    /// <summary>Several selectors in order: everything any of them rules out is dropped, then the first ranks, its ties broken by the second, and so on.</summary>
    [Serializable]
    public sealed class CompositeSelector : TargetSelector {

        [SerializeReference] private List<TargetSelector> _selectors = new List<TargetSelector>();

        public CompositeSelector() { }

        public CompositeSelector(params TargetSelector[] selectors) { _selectors = new List<TargetSelector>(selectors); }

        public IReadOnlyList<TargetSelector> Selectors => _selectors;

        public override bool TryScore(TargetingContext context, in TargetCandidate candidate, out float score) {
            score = 0f;
            for (var i = 0; i < _selectors.Count; i++) {
                float each;
                if (_selectors[i] == null) continue;
                if (!_selectors[i].TryScore(context, candidate, out each)) return false;
                if (i == 0) score = each;
            }
            return true;
        }

        public override int Choose(TargetingContext context, IReadOnlyList<TargetCandidate> candidates, float maxAngle) {
            var best = -1;
            var bestScores = new float[_selectors.Count];
            var scores = new float[_selectors.Count];
            for (var i = 0; i < candidates.Count; i++) {
                var candidate = candidates[i];
                if (candidate.Distance > context.AcquireRange || candidate.Angle > maxAngle || !ScoreAll(context, candidate, scores)) continue;
                if (best < 0 || Better(scores, bestScores) || (Same(scores, bestScores) && TargetingContext.Precedes(candidate, candidates[best]))) {
                    best = i;
                    Array.Copy(scores, bestScores, scores.Length);
                }
            }
            return best;
        }

        private bool ScoreAll(TargetingContext context, in TargetCandidate candidate, float[] scores) {
            for (var i = 0; i < _selectors.Count; i++) {
                if (_selectors[i] == null) { scores[i] = 0f; continue; }
                if (!_selectors[i].TryScore(context, candidate, out scores[i])) return false;
            }
            return true;
        }

        private static bool Better(float[] a, float[] b) {
            for (var i = 0; i < a.Length; i++) {
                if (Mathf.Abs(a[i] - b[i]) <= 1e-5f) continue;
                return a[i] < b[i];
            }
            return false;
        }

        private static bool Same(float[] a, float[] b) {
            for (var i = 0; i < a.Length; i++) if (Mathf.Abs(a[i] - b[i]) > 1e-5f) return false;
            return true;
        }
    }
}
