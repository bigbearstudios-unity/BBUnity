using System;
using UnityEngine;
using BBUnity.Tags;

namespace BBUnity.Combat {

    /// <summary>
    /// What a mitigation step may read about the damage it is shrinking: the raw amount, the damage type, and the defender's
    /// resistances already summed for that type (percentages together, flat amounts together), so a step never walks the defender's statistics.
    /// </summary>
    public readonly struct MitigationInput {

        public readonly float Raw;
        public readonly TagDefinition DamageType;
        /// <summary>The summed percentage resistance, as a 0..1 fraction.</summary>
        public readonly float Percentage;
        /// <summary>The summed flat resistance.</summary>
        public readonly float Flat;

        public MitigationInput(float raw, TagDefinition damageType, float percentage, float flat) {
            Raw = raw;
            DamageType = damageType;
            Percentage = percentage;
            Flat = flat;
        }
    }

    /// <summary>
    /// One step of a <see cref="MitigationDefinition"/>: takes the amount so far and returns the amount after the step. A pure function of
    /// its two arguments, so a preview and a real hit cannot disagree. A game adds its own (a defence-minus-attack formula).
    /// </summary>
    [Serializable]
    public abstract class MitigationStep {

        public abstract float Apply(float amount, in MitigationInput input);
    }

    /// <summary>Takes off the defender's summed percentage resistance, applied once (two 25% resistances remove 50%, not 25% twice).</summary>
    [Serializable]
    public sealed class PercentageResistanceStep : MitigationStep {

        public override float Apply(float amount, in MitigationInput input) {
            return amount * (1f - Mathf.Clamp01(input.Percentage));
        }
    }

    /// <summary>Subtracts the defender's summed flat resistance.</summary>
    [Serializable]
    public sealed class FlatResistanceStep : MitigationStep {

        public override float Apply(float amount, in MitigationInput input) {
            return amount - input.Flat;
        }
    }

    /// <summary>However much is mitigated, at least this much gets through. (A hit that dealt none of a statistic's damage never reaches the steps.)</summary>
    [Serializable]
    public sealed class MinimumDamageStep : MitigationStep {

        [SerializeField, Tooltip("The least damage that always gets through a hit that dealt some.")]
        private float _minimum = 1f;

        public MinimumDamageStep() { }

        public MinimumDamageStep(float minimum) {
            _minimum = minimum;
        }

        public float Minimum => _minimum;

        public override float Apply(float amount, in MitigationInput input) {
            return Mathf.Max(_minimum, amount);
        }
    }
}
