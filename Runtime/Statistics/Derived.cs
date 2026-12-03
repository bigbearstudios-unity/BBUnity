using System;
using System.Collections.Generic;
using System.Text;
using BBUnity.Composition;
using BBUnity.Support.Validation;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>
    /// Gives a statistic its base value from a formula over other statistics and variables (Attack from Strength, Carry Weight from
    /// a curve, a maximum from Vitality). It is evaluated when an input changes, not every frame, and a modifier still applies on top:
    /// "+10 attack power" on a derived attack. On a resource it sets the base of the maximum.
    /// </summary>
    [Serializable]
    public sealed class Derived : StatisticTrait, ITraitValidator {

        [SerializeReference] private StatisticFormula _formula;

        public Derived() { }

        public Derived(StatisticFormula formula) {
            _formula = formula;
        }

        public StatisticFormula Formula => _formula;

        public void Validate(TraitValidationContext context, List<ValidationIssue> issues) {
            var definition = context.Definition as StatisticDefinition;
            var name = context.Definition.name;
            if (_formula == null) {
                issues.Add(ValidationIssue.Warning("'Derived' on '" + name + "' has no formula (or its type is missing).", context.Definition));
                return;
            }

            var problem = _formula.Problem;
            if (problem != null) issues.Add(ValidationIssue.Error("The formula of '" + name + "': " + problem, context.Definition));

            var cycle = StatisticFormulaGraph.FindCycle(definition, null);
            if (cycle != null) issues.Add(ValidationIssue.Error("The formula of '" + name + "' reads itself through " + StatisticFormulaGraph.Describe(cycle) + ".", context.Definition));
        }
    }

    /// <summary>Finds cycles among derived statistics (A reads B and B reads A), which would never settle.</summary>
    public static class StatisticFormulaGraph {

        /// <summary>Normalises a statistic's asset name to what an expression writes: lower case with no spaces ("Move Speed" is <c>movespeed</c>).</summary>
        public static string NameKey(string name) {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            var text = new StringBuilder(name.Length);
            foreach (var c in name) {
                if (!char.IsWhiteSpace(c)) text.Append(char.ToLowerInvariant(c));
            }
            return text.ToString();
        }

        /// <summary>
        /// Looks for a path from the statistic back to itself through derived formulas. Formulas that name statistics by
        /// reference are followed directly; names in an expression are matched against <paramref name="known"/> (the entity's
        /// statistics, or every definition in the project). Returns the path (the statistic first and last), or null.
        /// </summary>
        public static List<StatisticDefinition> FindCycle(StatisticDefinition start, IReadOnlyList<StatisticDefinition> known) {
            if (start == null) return null;
            var path = new List<StatisticDefinition>();
            var finished = new HashSet<StatisticDefinition>();
            return Visit(start, start, known, path, finished) ? path : null;
        }

        public static string Describe(IReadOnlyList<StatisticDefinition> cycle) {
            var text = new StringBuilder();
            for (var i = 0; i < cycle.Count; i++) {
                if (i > 0) text.Append(" -> ");
                text.Append(cycle[i] != null ? cycle[i].name : "(none)");
            }
            return text.ToString();
        }

        /// <summary>The statistics a definition's formula reads, by reference and (through <paramref name="known"/>) by name. Not including variables.</summary>
        public static void Inputs(StatisticDefinition definition, IReadOnlyList<StatisticDefinition> known, List<StatisticDefinition> into) {
            var derived = definition != null ? definition.Get<Derived>() : null;
            if (derived == null || derived.Formula == null) return;
            derived.Formula.CollectStatistics(into);
            if (known == null) return;
            var names = new List<string>();
            derived.Formula.CollectNames(names);
            foreach (var name in names) {
                var key = NameKey(name);
                foreach (var candidate in known) {
                    if (candidate != null && NameKey(candidate.name) == key) { into.Add(candidate); break; }
                }
            }
        }

        private static bool Visit(StatisticDefinition start, StatisticDefinition current, IReadOnlyList<StatisticDefinition> known, List<StatisticDefinition> path, HashSet<StatisticDefinition> finished) {
            path.Add(current);
            var inputs = new List<StatisticDefinition>();
            Inputs(current, known, inputs);
            foreach (var input in inputs) {
                if (input == start) {
                    path.Add(start);
                    return true;
                }
                if (finished.Contains(input) || path.Contains(input)) continue;
                if (Visit(start, input, known, path, finished)) return true;
            }
            finished.Add(current);
            path.RemoveAt(path.Count - 1);
            return false;
        }
    }
}
