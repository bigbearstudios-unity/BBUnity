using System;
using System.ComponentModel;
using UnityEngine;

namespace BBUnity.Movement {

    /// <summary>
    /// Extra jumps in the air (a double jump). The jump from the ground comes from the profile's numbers and needs no ability. It is passive:
    /// the platforming body reads it, and each extra jump pays its costs and takes a charge if it has a cooldown or refills on the ground.
    /// </summary>
    [Serializable, DisplayName("Jump")]
    public sealed class Jump : MovementAbilityDefinition {

        [SerializeField, Min(0), Tooltip("Extra jumps before touching the ground again. 1 is a double jump.")]
        private int _airJumps = 1;
        [SerializeField, Min(0f), Tooltip("An extra jump's speed as a share of the profile's jump speed.")]
        private float _airJumpScale = 1f;
        [SerializeField, Tooltip("Walking off a ledge spends one extra jump.")]
        private bool _walkingOffUsesJump;

        public Jump() { }

        public Jump(int airJumps, float airJumpScale = 1f, bool walkingOffUsesJump = false) {
            _airJumps = Mathf.Max(0, airJumps);
            _airJumpScale = Mathf.Max(0f, airJumpScale);
            _walkingOffUsesJump = walkingOffUsesJump;
        }

        public int AirJumps => _airJumps;
        public float AirJumpScale => _airJumpScale;
        public bool WalkingOffUsesJump => _walkingOffUsesJump;
    }
}
