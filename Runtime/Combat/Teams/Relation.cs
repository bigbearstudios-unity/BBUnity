namespace BBUnity.Combat {

    /// <summary>How one entity stands toward another, from the first one's point of view.</summary>
    public enum Relation {

        /// <summary>Enemies: a hit is allowed.</summary>
        Hostile,

        /// <summary>Neither side: a hit is allowed unless the rules protect neutral entities or the pair forbids it.</summary>
        Neutral,

        /// <summary>Allies: a hit is refused unless friendly fire, the action or the pair allows it.</summary>
        Friendly,

        /// <summary>The same entity.</summary>
        Self,
    }

    /// <summary>What a team pair says about hitting each other, over the relation's own default.</summary>
    public enum PairPermission {

        /// <summary>No opinion: the relation's default and the friendly fire settings decide.</summary>
        Inherit,

        /// <summary>A hit between these two teams is always allowed, at full damage (a duel arena).</summary>
        Allow,

        /// <summary>A hit between these two teams is always refused (a truce).</summary>
        Forbid,
    }
}
