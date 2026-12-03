using System;
using System.Collections.Generic;

namespace BBUnity.Statistics {

    /// <summary>What a formula reads: the entity's statistics (by definition, or by name for a designer-written expression) and named variables.</summary>
    public interface IStatisticFormulaContext {

        /// <summary>A value statistic's value, or a resource's current value. 0 when the entity has no such statistic.</summary>
        float Statistic(StatisticDefinition definition);

        /// <summary>A statistic found by name, else a variable from a provider (such as <c>level</c>). 0 when neither exists.</summary>
        float Named(string name);
    }

    /// <summary>
    /// How a derived statistic gets its base value from other numbers: a weighted sum, a curve, or an expression. A formula is
    /// configuration only (shared by every entity that uses the asset) and is evaluated only when one of its inputs changes. It
    /// says which statistics and names it reads, so the entity can tell when to evaluate it again and the editor can reject a cycle.
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class StatisticFormula {

        public abstract float Evaluate(IStatisticFormulaContext context);

        /// <summary>Adds the statistics the formula reads by reference.</summary>
        public virtual void CollectStatistics(List<StatisticDefinition> into) { }

        /// <summary>Adds the names the formula reads: statistics by name, or variables. A name that is no statistic of the entity is a variable.</summary>
        public virtual void CollectNames(List<string> into) { }

        /// <summary>What is wrong with the formula as written (an expression that does not parse), or null.</summary>
        public virtual string Problem => null;
    }
}
