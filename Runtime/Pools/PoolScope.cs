namespace BBUnity.Pools {

    /// <summary>How long a pool lives (Architecture Decisions §3, pool scopes).</summary>
    public enum PoolScope {
        /// <summary>Shared effects and projectiles: kept until the session ends, whatever level is loaded.</summary>
        Session,
        /// <summary>Level-specific prefabs: emptied when the level's lifetime ends, unless warm retention keeps them.</summary>
        Level,
    }
}
