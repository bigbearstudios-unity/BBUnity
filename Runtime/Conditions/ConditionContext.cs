using BBUnity.Entities;
using BBUnity.Events;
using BBUnity.Identity;

namespace BBUnity.Conditions {

    /// <summary>
    /// What a condition can look at: who is asking (<see cref="Self"/>), an optional target, an optional counterparty (the
    /// shop or the interaction's owner), and the session services (events, seeded random, the game clock, the identity registry).
    /// The services are passed in until the <c>Game</c> facade exists (Todos 2.18), then they come from the session.
    /// </summary>
    public class ConditionContext {

        public EntityModel Self { get; set; }

        public EntityModel Target { get; set; }

        public IIdentified Counterparty { get; set; }

        public EventBus Events { get; set; }

        public RandomService Random { get; set; }

        public GameClock Clock { get; set; }

        public IdentityRegistry Identities { get; set; }
    }
}
