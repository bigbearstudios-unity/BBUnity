using System.Collections.Generic;
using BBUnity.Conditions;

namespace BBUnity.Combat.Reactions {

    /// <summary>
    /// Runs the outcomes of a landed hit on the session's <see cref="OutcomeRunner"/>, which is made and ticked by the first hit
    /// (so a delayed outcome in an on-hit list waits on game time and ends with the receiver). Plain logic: <see cref="DamageController"/> calls it.
    /// </summary>
    public static class HitOutcomes {

        private sealed class Ticker : ITickable {

            private readonly OutcomeRunner _runner;

            public Ticker(OutcomeRunner runner) { _runner = runner; }

            public void Tick(in TickInfo info) { _runner.Tick(); }
        }

        /// <summary>The session's outcome runner, made on first use and ticked in the late phase until the session ends.</summary>
        public static OutcomeRunner RunnerFor(GameSession session) {
            if (session == null) throw new System.ArgumentNullException(nameof(session));
            var existing = session.Get<OutcomeRunner>();
            if (existing != null) return existing;

            var runner = new OutcomeRunner(session.Clock);
            session.Register(runner);
            session.Ticks.Register(new Ticker(runner), TickPhase.Late, TickRate.EveryTick, default, session.Lifetime);
            return runner;
        }

        /// <summary>Runs the list for this hit. Does nothing for an empty list.</summary>
        public static void Run(GameSession session, IReadOnlyList<Outcome> outcomes, HitOutcomeContext context) {
            if (outcomes == null || outcomes.Count == 0) return;
            RunnerFor(session).Start(outcomes, context);
        }
    }
}
