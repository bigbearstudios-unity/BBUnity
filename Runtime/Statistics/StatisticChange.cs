using BBUnity.Events;
using BBUnity.Identity;

namespace BBUnity.Statistics {

    /// <summary>
    /// One change to a statistic: what it was, what it is, why (<see cref="Kind"/>), and who or what did it
    /// (<see cref="Source"/>). A change can carry the cause of the change (the hit behind a point of damage), which thresholds
    /// pass on so Death and Respawn can credit a kill.
    /// </summary>
    public readonly struct StatisticChange {

        public StatisticChange(StatisticDefinition statistic, float previous, float current, StatisticChangeKind kind, UniqueId source, object cause = null) {
            Statistic = statistic;
            Previous = previous;
            Current = current;
            Kind = kind;
            Source = source;
            Cause = cause;
        }

        public StatisticDefinition Statistic { get; }

        public float Previous { get; }

        public float Current { get; }

        /// <summary>Current minus previous: negative for damage and spending.</summary>
        public float Delta => Current - Previous;

        public StatisticChangeKind Kind { get; }

        /// <summary>The entity, item or effect that caused the change, or the default id when there is none.</summary>
        public UniqueId Source { get; }

        /// <summary>What the change came from beyond its source (a hit), or null. Typed loosely so Statistics does not depend on Combat.</summary>
        public object Cause { get; }
    }

    /// <summary>A statistic of an entity changed value. Published on the game bus by <see cref="StatisticState"/>.</summary>
    public readonly struct StatisticChanged : IGameEvent {

        public StatisticChanged(UniqueId entity, StatisticChange change) {
            Entity = entity;
            Change = change;
        }

        public UniqueId Entity { get; }

        public StatisticChange Change { get; }
    }
}
