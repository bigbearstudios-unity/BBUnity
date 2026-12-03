using BBUnity.Entities;
using BBUnity.Statistics;

namespace BBUnity.Magnitudes {

    /// <summary>What a <see cref="Magnitude"/> may read when it is resolved: the attacker, the entity whose tags it counts, and the stack count.</summary>
    public readonly struct MagnitudeContext {

        public MagnitudeContext(StatisticController attacker, EntityModel entity = null, int stacks = 1) {
            Attacker = attacker;
            Entity = entity;
            Stacks = stacks;
        }

        /// <summary>The attacker's statistics, or null for a magnitude with no attacker.</summary>
        public StatisticController Attacker { get; }

        /// <summary>The entity whose tags a <see cref="PerTagCountMagnitude"/> counts, or null (then it counts none).</summary>
        public EntityModel Entity { get; }

        /// <summary>How many stacks of a status effect there are, for <see cref="PerStackMagnitude"/>. 1 when there is no effect.</summary>
        public int Stacks { get; }
    }
}
