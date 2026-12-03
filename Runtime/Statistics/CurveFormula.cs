using System;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>A curve over one statistic: Carry Weight = a curve of Strength, so growth can flatten or steepen.</summary>
    [Serializable, System.ComponentModel.DisplayName("Curve")]
    public sealed class CurveFormula : StatisticFormula {

        [SerializeField] private StatisticDefinition _input;
        [SerializeField] private AnimationCurve _curve = AnimationCurve.Linear(0f, 0f, 100f, 100f);

        public CurveFormula() { }

        public CurveFormula(StatisticDefinition input, AnimationCurve curve) {
            _input = input;
            _curve = curve;
        }

        public StatisticDefinition Input => _input;

        public override float Evaluate(IStatisticFormulaContext context) {
            if (_input == null || _curve == null) return 0f;
            return _curve.Evaluate(context.Statistic(_input));
        }

        public override void CollectStatistics(List<StatisticDefinition> into) {
            if (_input != null) into.Add(_input);
        }

        public override string Problem => _input == null ? "A curve formula has no input statistic." : null;
    }
}
