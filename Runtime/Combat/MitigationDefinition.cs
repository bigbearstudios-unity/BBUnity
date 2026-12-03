using System.Collections.Generic;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>
    /// How a defender shrinks incoming damage: an ordered list of <see cref="MitigationStep"/>s. One asset per game or per kind of
    /// defender. The new asset holds the shipped default rule, which reproduces the old combat controller: resistance percentages summed and
    /// applied once, then flat resistances subtracted, then a minimum that always gets through. A game reorders the steps or adds its own.
    /// </summary>
    [CreateAssetMenu(fileName = "Mitigation_", menuName = "BBUnity/Combat/Mitigation Definition")]
    public sealed class MitigationDefinition : NamedDefinition {

        [SerializeReference] private List<MitigationStep> _steps = DefaultSteps();

        public IReadOnlyList<MitigationStep> Steps => _steps;

        /// <summary>
        /// The damage left after every step, in order. A hit that dealt nothing stays nothing (the steps never see it), and a step can
        /// never push the result below zero.
        /// </summary>
        public float Mitigate(in MitigationInput input) {
            if (input.Raw <= 0f) return 0f;
            var amount = input.Raw;
            for (var i = 0; i < _steps.Count; i++) {
                if (_steps[i] != null) amount = _steps[i].Apply(amount, input);
            }
            return amount > 0f ? amount : 0f;
        }

        /// <summary>The same, writing each step's before and after into <paramref name="trace"/> (the hit trace of a development build).</summary>
        public float Mitigate(in MitigationInput input, List<MitigationStepTrace> trace) {
            if (trace == null) return Mitigate(input);
            if (input.Raw <= 0f) return 0f;
            var amount = input.Raw;
            for (var i = 0; i < _steps.Count; i++) {
                if (_steps[i] == null) continue;
                var before = amount;
                amount = _steps[i].Apply(amount, input);
                trace.Add(new MitigationStepTrace(_steps[i].GetType().Name, before, amount));
            }
            return amount > 0f ? amount : 0f;
        }

        /// <summary>The default rule as a list: percentage, then flat, then the minimum.</summary>
        public static List<MitigationStep> DefaultSteps(float minimum = 1f) {
            return new List<MitigationStep> { new PercentageResistanceStep(), new FlatResistanceStep(), new MinimumDamageStep(minimum) };
        }

        private static MitigationDefinition s_default;

        /// <summary>The one shared default-rule definition, used by every entity that names no mitigation of its own. Never saved or edited.</summary>
        public static MitigationDefinition Default {
            get {
                if (s_default == null) {
                    s_default = CreateDefault();
                    s_default.name = "Default Mitigation";
                    s_default.hideFlags = HideFlags.HideAndDontSave;
                }
                return s_default;
            }
        }

        /// <summary>A default-rule definition made in code, for a test or a controller with no asset assigned.</summary>
        public static MitigationDefinition CreateDefault(float minimum = 1f) {
            var definition = CreateInstance<MitigationDefinition>();
            definition._steps = DefaultSteps(minimum);
            return definition;
        }
    }
}
