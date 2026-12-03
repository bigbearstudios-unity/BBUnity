namespace BBUnity.Conditions {

    /// <summary>
    /// What an outcome acts on: everything a condition sees, plus the <see cref="Source"/> (what ran it, so effects it applies
    /// can be cleaned up by source) and the <see cref="Lifetime"/> it runs under. When that lifetime ends, whatever
    /// the outcome has not yet done is cancelled. Hit information joins the context with the combat item (Phase 5).
    /// </summary>
    public class OutcomeContext : ConditionContext {

        /// <summary>What ran the outcome (a hit, an interaction, a status effect instance).</summary>
        public Identity.UniqueId Source { get; set; }

        /// <summary>The level, entity or session lifetime the outcome runs under. A run with none is never cancelled.</summary>
        public Lifetime Lifetime { get; set; }
    }
}
