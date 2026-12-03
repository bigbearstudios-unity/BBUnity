using BBUnity.Statistics;

namespace BBUnity.Combat {

    /// <summary>
    /// One raw, pre-mitigation damage amount aimed at a resource statistic: the definition travels with the amount, since
    /// the attacker resolves it and the defender applies it, two different entities.
    /// </summary>
    public readonly struct StatisticDamage {

        public readonly ResourceStatisticDefinition Statistic;
        public readonly float Amount;

        /// <summary>The damage type (Fire) that picks the defender's matching resistances, or null to use the hit's tags.</summary>
        public readonly BBUnity.Tags.TagDefinition DamageType;

        public StatisticDamage(ResourceStatisticDefinition statistic, float amount, BBUnity.Tags.TagDefinition damageType = null) {
            Statistic = statistic;
            Amount = amount;
            DamageType = damageType;
        }
    }
}
