using System;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>
    /// Changes the resource by an amount every interval of game time: mana regenerating (positive), or poison draining health
    /// (negative). The delay holds it back after the resource is reduced by damage or spending, so it does not refill while
    /// the entity is still being hurt; the first point comes one full interval after the delay ends.
    /// </summary>
    [BBUnityMovedFrom(null, null, "ResourceRegeneration")]
    [Serializable, System.ComponentModel.DisplayName("Regeneration")]
    public sealed class RegenerationEffector : ResourceEffector {

        // A floor for the interval, so a zero or negative value cannot turn into an unbounded loop.
        private const float MinimumInterval = 0.01f;
        private const int MaximumStepsPerTick = 100;

        [SerializeField, Tooltip("Added to the current value each interval. Negative drains instead.")]
        private float _amount = 1f;

        [SerializeField, Tooltip("Seconds of game time between each application of the amount.")]
        private float _intervalSeconds = 1f;

        [SerializeField, Tooltip("Seconds after the resource is last reduced (damage or spending) before this resumes.")]
        private float _delayAfterReductionSeconds;

        public RegenerationEffector() { }

        public RegenerationEffector(float amount, float intervalSeconds, float delayAfterReductionSeconds = 0f) {
            _amount = amount;
            _intervalSeconds = intervalSeconds;
            _delayAfterReductionSeconds = delayAfterReductionSeconds;
        }

        public float Amount => _amount;

        public float IntervalSeconds => _intervalSeconds;

        public float DelayAfterReductionSeconds => _delayAfterReductionSeconds;

        protected override ResourceEffectorInstance Create(ResourceStatistic resource) {
            return new Instance(this, resource);
        }

        private sealed class Instance : ResourceEffectorInstance {

            private readonly RegenerationEffector _effector;
            private float _timer;

            public Instance(RegenerationEffector effector, ResourceStatistic resource) : base(resource) {
                _effector = effector;
            }

            public override void Tick(float deltaTime) {
                var amount = _effector._amount;
                if (amount == 0f) return;

                if (NothingToDo(amount) || Resource.SecondsSinceReduction < _effector._delayAfterReductionSeconds) {
                    _timer = 0f;
                    return;
                }

                var interval = Mathf.Max(_effector._intervalSeconds, MinimumInterval);
                _timer += deltaTime;
                var steps = 0;
                while (_timer >= interval && steps < MaximumStepsPerTick) {
                    _timer -= interval;
                    steps++;
                    Resource.Change(amount, StatisticChangeKind.Effect);
                    if (NothingToDo(amount)) {
                        _timer = 0f;
                        return;
                    }
                }
                if (steps == MaximumStepsPerTick) _timer = 0f;
            }

            private bool NothingToDo(float amount) {
                return amount > 0f ? Resource.IsAtMaximum : Resource.IsAtMinimum;
            }
        }
    }
}
