using System;
using BBUnity.Composition;

namespace BBUnity.Statistics {

    /// <summary>
    /// An optional feature of a <see cref="StatisticDefinition"/> (a range, a rounding rule, regeneration, thresholds, display
    /// details). Value and resource are the two required kinds; everything else is a trait, so "Health", "Mana" and "Poise"
    /// are ordinary definitions with different traits and Core names none of them.
    /// </summary>
    [Serializable]
    public abstract class StatisticTrait : Trait {
    }
}
