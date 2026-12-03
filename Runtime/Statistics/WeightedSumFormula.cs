using System;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>A constant plus other statistics each times a weight: Attack = 5 + Strength x 2 + Dexterity x 0.5.</summary>
    [Serializable, System.ComponentModel.DisplayName("Weighted Sum")]
    public sealed class WeightedSumFormula : StatisticFormula {

        [Serializable]
        public struct Term {

            [SerializeField] private StatisticDefinition _statistic;
            [SerializeField] private float _weight;

            public Term(StatisticDefinition statistic, float weight) {
                _statistic = statistic;
                _weight = weight;
            }

            public StatisticDefinition Statistic => _statistic;

            public float Weight => _weight;
        }

        [SerializeField] private float _constant;
        [SerializeField] private List<Term> _terms = new List<Term>();

        public WeightedSumFormula() { }

        public WeightedSumFormula(float constant, params Term[] terms) {
            _constant = constant;
            _terms = new List<Term>(terms);
        }

        public float Constant => _constant;

        public IReadOnlyList<Term> Terms => _terms;

        public override float Evaluate(IStatisticFormulaContext context) {
            var sum = _constant;
            for (var i = 0; i < _terms.Count; i++) {
                if (_terms[i].Statistic != null) sum += context.Statistic(_terms[i].Statistic) * _terms[i].Weight;
            }
            return sum;
        }

        public override void CollectStatistics(List<StatisticDefinition> into) {
            for (var i = 0; i < _terms.Count; i++) {
                if (_terms[i].Statistic != null) into.Add(_terms[i].Statistic);
            }
        }
    }
}
