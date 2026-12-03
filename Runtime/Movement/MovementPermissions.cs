using System;

namespace BBUnity.Movement {

    /// <summary>What movement is allowed to do right now. States set it; modifiers can lock parts of it.</summary>
    [Flags]
    public enum MovementPermissions {
        None = 0,
        Horizontal = 1,
        Jump = 2,
        Facing = 4,
        Abilities = 8,
        All = Horizontal | Jump | Facing | Abilities
    }
}
