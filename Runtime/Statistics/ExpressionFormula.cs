using System;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>
    /// An expression over statistics and variables, such as <c>strength * 2 + level</c> (see <see cref="StatisticExpression"/>). A name
    /// is a statistic of the entity (its asset name, ignoring case and spaces) or, when there is none, a variable from a provider
    /// (<c>level</c> comes from progression). It is parsed once, the first time it is used.
    /// </summary>
    [Serializable, System.ComponentModel.DisplayName("Expression")]
    public sealed class ExpressionFormula : StatisticFormula {

        [SerializeField, Tooltip("For example: strength * 2 + level. Functions: min, max, abs, floor, ceil, round, sqrt, pow, clamp, lerp.")]
        private string _expression = string.Empty;

        [NonSerialized] private StatisticExpression _parsed;
        [NonSerialized] private string _parsedFrom;
        [NonSerialized] private string _error;

        public ExpressionFormula() { }

        public ExpressionFormula(string expression) {
            _expression = expression;
        }

        public string Expression => _expression;

        public override string Problem {
            get {
                Parse();
                return _error;
            }
        }

        public override float Evaluate(IStatisticFormulaContext context) {
            Parse();
            return _parsed == null ? 0f : _parsed.Evaluate(context);
        }

        public override void CollectNames(List<string> into) {
            Parse();
            if (_parsed != null) _parsed.CollectNames(into);
        }

        private void Parse() {
            if (_parsedFrom == _expression && (_parsed != null || _error != null)) return;
            _parsedFrom = _expression;
            _parsed = null;
            StatisticExpression parsed;
            string error;
            if (StatisticExpression.TryParse(_expression, out parsed, out error)) {
                _parsed = parsed;
                _error = null;
            } else {
                _error = error;
            }
        }
    }
}
