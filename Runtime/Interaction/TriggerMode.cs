namespace BBUnity.Interaction {

    /// <summary>When a trigger volume counts as set off.</summary>
    public enum TriggerMode {
        /// <summary>When an accepted object enters (a pulse).</summary>
        Enter,
        /// <summary>When an accepted object leaves (a pulse).</summary>
        Exit,
        /// <summary>While any accepted object is inside (a level).</summary>
        Occupied,
        /// <summary>While at least the required number of accepted objects are inside (a level).</summary>
        Count,
    }
}
