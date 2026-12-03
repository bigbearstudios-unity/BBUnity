using System;
using System.Collections.Generic;
using BBUnity.Composition;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>A condition and what happens when it is met: one entry of a <see cref="StatisticThresholds"/> trait. It has a stable id, so a set's entry can replace one threshold (the flinch amount) without copying the others.</summary>
    [Serializable]
    public sealed class StatisticThreshold : LayerItem, ILayerContainer {

        [SerializeField, Tooltip("A name for the threshold, carried on its events so a listener can tell them apart (Staggered, Flinched).")]
        private string _name = string.Empty;

        [SerializeReference] private StatisticThresholdCondition _condition;

        [SerializeReference] private List<StatisticThresholdReaction> _reactions = new List<StatisticThresholdReaction>();

        public StatisticThreshold() { }

        public StatisticThreshold(string name, StatisticThresholdCondition condition, params StatisticThresholdReaction[] reactions) {
            _name = name ?? string.Empty;
            _condition = condition;
            _reactions = new List<StatisticThresholdReaction>(reactions);
        }

        public string Name => _name ?? string.Empty;

        public StatisticThresholdCondition Condition => _condition;

        public IReadOnlyList<StatisticThresholdReaction> Reactions => _reactions;

        /// <summary>
        /// This threshold with any of its condition or reactions replaced by an override of the same id (a copy is made only when
        /// something is replaced, so the shared definition is never changed). Returns this threshold when nothing applies.
        /// </summary>
        public StatisticThreshold WithOverrides(IReadOnlyList<LayerItem> overrides) {
            if (overrides == null || overrides.Count == 0) return this;
            var condition = ItemOverrides.Pick(_condition, overrides);
            List<StatisticThresholdReaction> reactions = null;
            for (var i = 0; i < _reactions.Count; i++) {
                var picked = ItemOverrides.Pick(_reactions[i], overrides);
                if (ReferenceEquals(picked, _reactions[i])) continue;
                if (reactions == null) reactions = new List<StatisticThresholdReaction>(_reactions);
                reactions[i] = picked;
            }
            if (ReferenceEquals(condition, _condition) && reactions == null) return this;
            var copy = (StatisticThreshold)MemberwiseClone();
            copy._condition = condition;
            if (reactions != null) copy._reactions = reactions;
            return copy;
        }

        public void AddNestedItems(List<LayerItem> items) {
            if (_condition != null) items.Add(_condition);
            foreach (var reaction in _reactions) {
                if (reaction != null) items.Add(reaction);
            }
        }
    }
}
