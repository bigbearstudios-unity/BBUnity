using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>
    /// A number made of a base value plus modifiers: strength, move speed, attack power, a resistance. It may be derived
    /// (a formula over other statistics) through the <c>Derived</c> trait. Every value statistic accepts modifiers; one nobody
    /// modifies is simply a fixed number.
    /// </summary>
    [CreateAssetMenu(fileName = "Statistic_", menuName = "BBUnity/Statistics/Value Statistic Definition")]
    public class ValueStatisticDefinition : StatisticDefinition {
    }
}
