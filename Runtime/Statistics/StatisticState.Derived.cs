using System;
using System.Collections.Generic;
using BBUnity.Diagnostics;

namespace BBUnity.Statistics {

    public sealed partial class StatisticState {

        // One derived statistic: where its formula writes (a value statistic, or the maximum of a resource) and what it reads.
        private sealed class DerivedBinding {
            public StatisticDefinition Definition;
            public ValueStatistic Target;
            public StatisticFormula Formula;
            public readonly List<StatisticDefinition> Inputs = new List<StatisticDefinition>();
            public bool UsesVariables;
            public bool Rejected;
            public bool Reported;
        }

        private sealed class FormulaContext : IStatisticFormulaContext {

            private readonly StatisticState _state;

            public FormulaContext(StatisticState state) { _state = state; }

            public float Statistic(StatisticDefinition definition) {
                object found;
                if (definition == null || !_state._byDefinition.TryGetValue(definition, out found)) return 0f;
                var value = found as ValueStatistic;
                return value != null ? value.Value : ((ResourceStatistic)found).Current;
            }

            public float Named(string name) {
                StatisticDefinition definition;
                if (_state._byName.TryGetValue(StatisticFormulaGraph.NameKey(name), out definition)) return Statistic(definition);
                float variable;
                for (var i = 0; i < _state._variables.Count; i++) {
                    if (_state._variables[i].TryGetVariable(name, out variable)) return variable;
                }
                return 0f;
            }
        }

        private readonly List<DerivedBinding> _derived = new List<DerivedBinding>();
        private readonly Dictionary<StatisticDefinition, List<DerivedBinding>> _dependents = new Dictionary<StatisticDefinition, List<DerivedBinding>>();
        private readonly List<IStatisticVariables> _variables = new List<IStatisticVariables>();
        private readonly List<StatisticDefinition> _known = new List<StatisticDefinition>();
        private readonly List<string> _names = new List<string>();
        private FormulaContext _formulaContext;

        /// <summary>Adds a source of named numbers for formulas (such as <c>level</c>) and evaluates the formulas again when it changes.</summary>
        public void AddVariables(IStatisticVariables variables) {
            if (variables == null) throw new ArgumentNullException(nameof(variables));
            if (_variables.Contains(variables)) return;
            _variables.Add(variables);
            variables.VariableChanged += OnVariablesChanged;
            OnVariablesChanged();
        }

        public void RemoveVariables(IStatisticVariables variables) {
            if (variables == null || !_variables.Remove(variables)) return;
            variables.VariableChanged -= OnVariablesChanged;
            OnVariablesChanged();
        }

        /// <summary>True if the statistic has a formula that was rejected (it reads itself), so it keeps its base value.</summary>
        public bool IsFormulaRejected(StatisticDefinition definition) {
            foreach (var binding in _derived) {
                if (binding.Definition == definition) return binding.Rejected;
            }
            return false;
        }

        private void RegisterDerived(StatisticDefinition definition, ValueStatistic target) {
            var derived = definition.Get<Derived>();
            if (derived == null || derived.Formula == null) return;
            _derived.Add(new DerivedBinding { Definition = definition, Target = target, Formula = derived.Formula });
        }

        private void OnVariablesChanged() {
            if (_derived.Count == 0) return;
            RebindDerived();
        }

        // Works out what each formula reads, rejects cycles, and evaluates everything once. It runs when statistics are added
        // and when a source of variables comes or goes; after that a formula is evaluated only when one of its inputs changes.
        private void RebindDerived() {
            if (_derived.Count == 0) return;
            if (_formulaContext == null) _formulaContext = new FormulaContext(this);

            _known.Clear();
            foreach (var pair in _byDefinition) _known.Add(pair.Key);
            _dependents.Clear();

            foreach (var binding in _derived) {
                binding.Inputs.Clear();
                binding.UsesVariables = false;

                var cycle = StatisticFormulaGraph.FindCycle(binding.Definition, _known);
                binding.Rejected = cycle != null;
                if (binding.Rejected) {
                    if (!binding.Reported) FailureHook.Error("The formula of '" + binding.Definition.name + "' reads itself (" + StatisticFormulaGraph.Describe(cycle) + "), so it is ignored and the statistic keeps its base value.");
                    binding.Reported = true;
                    continue;
                }

                binding.Formula.CollectStatistics(binding.Inputs);
                _names.Clear();
                binding.Formula.CollectNames(_names);
                foreach (var name in _names) {
                    StatisticDefinition named;
                    if (_byName.TryGetValue(StatisticFormulaGraph.NameKey(name), out named)) binding.Inputs.Add(named);
                    else binding.UsesVariables = true;
                }

                foreach (var input in binding.Inputs) {
                    List<DerivedBinding> list;
                    if (!_dependents.TryGetValue(input, out list)) {
                        list = new List<DerivedBinding>();
                        _dependents[input] = list;
                    }
                    if (!list.Contains(binding)) list.Add(binding);
                }
            }

            foreach (var binding in _derived) {
                if (!binding.Rejected) Evaluate(binding);
            }
        }

        private void NotifyDependents(StatisticDefinition changed) {
            List<DerivedBinding> list;
            if (_dependents.Count == 0 || !_dependents.TryGetValue(changed, out list)) return;
            // Copy by index: evaluating one may add nothing here, but a change can notify again.
            for (var i = 0; i < list.Count; i++) Evaluate(list[i]);
        }

        private void Evaluate(DerivedBinding binding) {
            var value = binding.Formula.Evaluate(_formulaContext);
            if (float.IsNaN(value) || float.IsInfinity(value)) value = 0f;
            binding.Target.Base = value;
        }

        private void ClearDerived() {
            foreach (var variables in _variables) variables.VariableChanged -= OnVariablesChanged;
            _variables.Clear();
            _derived.Clear();
            _dependents.Clear();
            _known.Clear();
        }
    }
}
