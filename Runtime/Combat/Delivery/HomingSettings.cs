using System;
using BBUnity.Combat.Targeting;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// How a projectile steers toward a target: it finds one with a selector among the candidates of its filter (relation, range, view), turns
    /// toward it at a fixed rate each step, and lets go of it after being without one for a while. A turn rate of zero is no homing. It is
    /// deterministic: the same flight and the same targets give the same path.
    /// </summary>
    [Serializable]
    public sealed class HomingSettings {

        [SerializeField, Min(0f), Tooltip("Degrees per second it can turn toward its target. 0 is no homing.")] private float _turnRateDegrees;
        [SerializeReference, Tooltip("Which candidate it chases.")] private TargetSelector _selector = new Nearest();
        [SerializeField, Tooltip("Who it may chase and from how far.")] private CandidateFilter _filter = new CandidateFilter(TargetRelations.Hostile, 8f);
        [SerializeField, Tooltip("Chases the firer's own target first, when the firer has one (a lock-on's missile).")] private bool _preferFirersTarget = true;
        [SerializeField, Min(0f), Tooltip("Seconds without a valid target before it gives up the one it had.")] private float _loseAfterSeconds = 0.5f;
        [SerializeField, Min(0.02f), Tooltip("Seconds between searches while it has no target.")] private float _searchInterval = 0.1f;

        public HomingSettings() { }

        public HomingSettings(float turnRateDegrees, TargetSelector selector = null, CandidateFilter filter = null) {
            _turnRateDegrees = turnRateDegrees;
            if (selector != null) _selector = selector;
            if (filter != null) _filter = filter;
        }

        public bool Enabled => _turnRateDegrees > 0f;
        public float TurnRateDegrees => _turnRateDegrees;
        public TargetSelector Selector => _selector ?? (_selector = new Nearest());
        public CandidateFilter Filter => _filter ?? (_filter = new CandidateFilter(TargetRelations.Hostile, 8f));
        public bool PreferFirersTarget => _preferFirersTarget;
        public float LoseAfterSeconds => _loseAfterSeconds;
        public float SearchInterval => _searchInterval;
    }
}
