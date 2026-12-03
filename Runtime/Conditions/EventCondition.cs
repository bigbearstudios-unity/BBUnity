using System;
using BBUnity.Events;

namespace BBUnity.Conditions {

    /// <summary>
    /// Matches a published event by its fields (<c>EntityDied</c> where the victim has the tag "Goblin"). Quests, achievements
    /// and tutorials hold these as data, so a designer can match events without code. It is separate from
    /// <see cref="Condition"/>: a condition asks about the current state, this asks about an event that just happened.
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class EventCondition {

        /// <summary>The event type this condition looks at.</summary>
        public abstract Type EventType { get; }

        /// <summary>True if the event is of this condition's type and matches. Does not allocate.</summary>
        public bool Matches<T>(in T gameEvent) where T : struct, IGameEvent {
            var typed = this as EventCondition<T>;
            return typed != null && typed.Matches(gameEvent);
        }
    }

    /// <summary>An event condition for one event type. Subclass it and say what matches.</summary>
    [Serializable]
    public abstract class EventCondition<TEvent> : EventCondition where TEvent : struct, IGameEvent {

        public sealed override Type EventType => typeof(TEvent);

        public abstract bool Matches(in TEvent gameEvent);
    }
}
