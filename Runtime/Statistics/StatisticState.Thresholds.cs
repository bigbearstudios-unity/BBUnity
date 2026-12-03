using System;
using System.Collections.Generic;
using BBUnity.Diagnostics;
using BBUnity.Identity;

namespace BBUnity.Statistics {

    public sealed partial class StatisticState {

        // The most queued evaluations one change may cause (a reaction that changes a resource that fires a reaction ...).
        private const int MaximumEvaluationsPerChange = 256;

        private sealed class ThresholdBinding {
            public ResourceStatistic Resource;
            public StatisticThreshold Threshold;
            public StatisticThresholdConditionInstance Condition;
            public StatisticThresholdReactionInstance[] Reactions;
            public UniqueId Source;
        }

        private readonly struct PendingEvaluation {

            public readonly ResourceStatistic Resource;
            public readonly StatisticChange Change;
            public readonly bool HasChange;
            public readonly float DeltaTime;

            public PendingEvaluation(ResourceStatistic resource, StatisticChange change, bool hasChange, float deltaTime) {
                Resource = resource;
                Change = change;
                HasChange = hasChange;
                DeltaTime = deltaTime;
            }
        }

        private readonly List<ThresholdBinding> _thresholdBindings = new List<ThresholdBinding>();
        private readonly List<PendingEvaluation> _pending = new List<PendingEvaluation>();
        private int _pendingIndex;
        private bool _evaluating;

        /// <summary>Raised for every threshold that fires, whether or not it has a Raise Event reaction (a HUD, a state that waits for a stagger).</summary>
        public event Action<StatisticThresholdReached> ThresholdReached;

        /// <summary>Raised when a threshold whose condition holds stops holding.</summary>
        public event Action<StatisticThresholdLeft> ThresholdLeft;

        /// <summary>
        /// Looks at every threshold once with no change, so a condition that already holds when the entity is built (full at the
        /// start, at minimum from a save) fires. The entity calls it after it is built.
        /// </summary>
        public void EvaluateThresholds() {
            foreach (var resource in _resources) EvaluateThresholds(resource, default, false, 0f);
        }

        /// <summary>
        /// Makes the statistic's accumulating conditions forget what they gathered, and lets their reactions release what
        /// they gave (a granted Flinched tag goes): the state that consumed a flinch calls it. A level condition is left
        /// alone, because it ends by itself when the resource moves.
        /// </summary>
        public void ResetThresholds(StatisticDefinition definition) {
            foreach (var binding in _thresholdBindings) {
                if (binding.Resource.Definition != definition) continue;
                binding.Condition.Reset();
                if (!binding.Threshold.Condition.IsAccumulating) continue;

                var context = new StatisticThresholdContext(_context.Entity, _events, _owner, binding.Resource, binding.Threshold, binding.Source, default, false);
                var reactions = binding.Reactions;
                for (var i = 0; i < reactions.Length; i++) {
                    try {
                        reactions[i].Released(context);
                    }
                    catch (Exception exception) {
                        FailureHook.Exception(exception);
                    }
                }
            }
        }

        private void RegisterThresholds(ResourceStatistic resource) {
            var thresholds = resource.Definition.Get<StatisticThresholds>();
            if (thresholds == null) return;

            var index = 0;
            foreach (var threshold in thresholds.ItemsWith(resource.ItemOverrides)) {
                index++;
                if (threshold == null || threshold.Condition == null) continue;
                var source = UniqueId.RuntimeOnly(StableHash.Combine(StableHash.Combine(StableHash.Empty, resource.Definition.Id.Hash), (ulong)index));
                var reactions = new List<StatisticThresholdReactionInstance>();
                foreach (var reaction in threshold.Reactions) {
                    if (reaction != null) reactions.Add(reaction.CreateInstance(resource));
                }
                _thresholdBindings.Add(new ThresholdBinding {
                    Resource = resource,
                    Threshold = threshold,
                    Condition = threshold.Condition.CreateInstance(resource),
                    Reactions = reactions.ToArray(),
                    Source = source
                });
                if (threshold.Condition.NeedsTick) _staticTick = true;
            }
        }

        // Looks at the resource's thresholds. A reaction can change statistics, which asks for more evaluations while this one runs,
        // so they are queued and done in order.
        private void EvaluateThresholds(ResourceStatistic resource, in StatisticChange change, bool hasChange, float deltaTime) {
            if (_thresholdBindings.Count == 0) return;
            _pending.Add(new PendingEvaluation(resource, change, hasChange, deltaTime));
            if (_evaluating) return;

            _evaluating = true;
            try {
                var count = 0;
                while (_pendingIndex < _pending.Count) {
                    var next = _pending[_pendingIndex++];
                    if (++count > MaximumEvaluationsPerChange) {
                        FailureHook.Error("Statistic thresholds keep triggering each other (more than " + MaximumEvaluationsPerChange + " evaluations from one change). Check for a threshold whose reaction undoes its own condition.");
                        break;
                    }
                    Evaluate(next);
                }
            }
            finally {
                _pending.Clear();
                _pendingIndex = 0;
                _evaluating = false;
            }
        }

        private void Evaluate(in PendingEvaluation next) {
            var ticking = !next.HasChange && next.DeltaTime > 0f;
            for (var i = 0; i < _thresholdBindings.Count; i++) {
                var binding = _thresholdBindings[i];
                if (binding.Resource != next.Resource) continue;
                if (ticking && !binding.Threshold.Condition.NeedsTick) continue;

                var signal = binding.Condition.Evaluate(next.Change, next.HasChange, next.DeltaTime);
                if (signal == StatisticThresholdSignal.None) continue;
                Fire(binding, signal, next.Change, next.HasChange);
            }
        }

        private void Fire(ThresholdBinding binding, StatisticThresholdSignal signal, in StatisticChange change, bool hasChange) {
            var context = new StatisticThresholdContext(_context.Entity, _events, _owner, binding.Resource, binding.Threshold, binding.Source, change, hasChange);
            var reached = signal == StatisticThresholdSignal.Reached;

            if (reached) ThresholdReached?.Invoke(new StatisticThresholdReached(_owner, binding.Resource.Definition, binding.Threshold.Name, change));
            else ThresholdLeft?.Invoke(new StatisticThresholdLeft(_owner, binding.Resource.Definition, binding.Threshold.Name, change));

            var reactions = binding.Reactions;
            for (var i = 0; i < reactions.Length; i++) {
                var reaction = reactions[i];
                try {
                    if (reached) reaction.Reached(context);
                    else reaction.Left(context);
                }
                catch (Exception exception) {
                    FailureHook.Exception(exception);
                }
            }
        }

        private void ClearThresholds() {
            _thresholdBindings.Clear();
            _pending.Clear();
            _pendingIndex = 0;
        }
    }
}
