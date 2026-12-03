using System;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>
    /// Refills the resource once it has gone a set time without being reduced by damage or spending: a shield that comes back
    /// after a quiet moment. It refills at a rate per second, or all at once when the rate is zero.
    /// </summary>
    [BBUnityMovedFrom(null, null, "ResourceDelayedRefill")]
    [Serializable, System.ComponentModel.DisplayName("Delayed Refill")]
    public sealed class DelayedRefillEffector : ResourceEffector {

        [SerializeField, Tooltip("Seconds without damage or spending before the refill starts.")]
        private float _delaySeconds = 3f;

        [SerializeField, Tooltip("Points refilled per second once it starts. Zero refills the whole resource at once.")]
        private float _perSecond;

        public DelayedRefillEffector() { }

        public DelayedRefillEffector(float delaySeconds, float perSecond = 0f) {
            _delaySeconds = delaySeconds;
            _perSecond = perSecond;
        }

        public float DelaySeconds => _delaySeconds;

        public float PerSecond => _perSecond;

        protected override ResourceEffectorInstance Create(ResourceStatistic resource) {
            return new Instance(this, resource);
        }

        private sealed class Instance : ResourceEffectorInstance {

            private readonly DelayedRefillEffector _effector;

            public Instance(DelayedRefillEffector effector, ResourceStatistic resource) : base(resource) {
                _effector = effector;
            }

            public override void Tick(float deltaTime) {
                if (Resource.IsAtMaximum || Resource.SecondsSinceReduction < _effector._delaySeconds) return;
                var amount = _effector._perSecond <= 0f ? Resource.Maximum.Value - Resource.Current : _effector._perSecond * deltaTime;
                Resource.Change(amount, StatisticChangeKind.Effect);
            }
        }
    }
}
