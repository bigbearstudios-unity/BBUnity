using System;
using System.Collections.Generic;

namespace BBUnity.Statistics {

    /// <summary>
    /// A source of named numbers for derived formulas that are not statistics (<c>level</c>, from progression), so Statistics does
    /// not depend on whatever owns them. It raises <see cref="VariableChanged"/> when a number changes so the formulas that read it
    /// are evaluated again.
    /// </summary>
    public interface IStatisticVariables {

        bool TryGetVariable(string name, out float value);

        event Action VariableChanged;
    }

    /// <summary>A plain set of named numbers. Names ignore case.</summary>
    public sealed class StatisticVariables : IStatisticVariables {

        private readonly Dictionary<string, float> _values = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        public event Action VariableChanged;

        public void Set(string name, float value) {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("A variable needs a name.", nameof(name));
            float existing;
            if (_values.TryGetValue(name, out existing) && existing == value) return;
            _values[name] = value;
            VariableChanged?.Invoke();
        }

        public bool TryGetVariable(string name, out float value) {
            return _values.TryGetValue(name, out value);
        }
    }
}
