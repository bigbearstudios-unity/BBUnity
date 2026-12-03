using UnityEngine;

namespace BBUnity.Combat.Targeting {

    /// <summary>
    /// How an entity picks what its actions aim at: the mode (aim only, aim assist, automatic, lock-on), the selector that ranks the candidates, who
    /// may be a candidate, and how often it looks. Shared by every entity that uses it; a targeting controller holds one.
    /// </summary>
    [CreateAssetMenu(fileName = "Targeting_", menuName = "BBUnity/Combat/Targeting Definition")]
    public sealed class TargetingDefinition : ScriptableObject {

        [SerializeReference, Tooltip("What the entity does with its candidates. Aim only never targets anything.")] private TargetingMode _mode = new AimOnly();
        [SerializeReference, Tooltip("Which candidate is best.")] private TargetSelector _selector = new Nearest();
        [SerializeField] private CandidateFilter _filter = new CandidateFilter();
        [SerializeField, Min(0.02f), Tooltip("Seconds between searches. Entities are spread across ticks, so many looking at once cost little.")] private float _searchInterval = 0.1f;

        public TargetingMode Mode => _mode ?? (_mode = new AimOnly());
        public TargetSelector Selector => _selector ?? (_selector = new Nearest());
        public CandidateFilter Filter => _filter ?? (_filter = new CandidateFilter());
        public float SearchInterval => _searchInterval;

        /// <summary>How far a search reaches: the filter's range, or the mode's break distance when that is further.</summary>
        public float SearchRange => Mathf.Max(Filter.Range, Mode.BreakRange);
    }
}
