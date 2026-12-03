using System;
using UnityEngine;

namespace BBUnity.Movement {

    /// <summary>
    /// The body-independent numbers movement computes with, in world units and seconds. A <see cref="MovementProfileDefinition"/> holds them;
    /// a controller with no profile yet builds them from its own old fields. The last four are neutral by default (they change nothing).
    /// </summary>
    [Serializable]
    public struct MovementNumbers {

        [Header("Ground")]
        public float TopSpeed;
        public float Acceleration;
        public float GroundedDeceleration;
        public float AirborneDeceleration;
        [Tooltip("Any horizontal input counts as full input.")]
        public bool SnapInput;
        [Tooltip("The vertical speed held while standing on the ground.")]
        public float GroundingForce;
        [Tooltip("The extra downward probe while grounded and moving, to keep contact over the edge of a downhill slope.")]
        public float SlopeStickDistance;

        [Header("Air and jump")]
        public float JumpSpeed;
        public float Gravity;
        public float MaximumFallSpeed;
        [Tooltip("Gravity multiplier while rising after the jump button is released, so a tap gives a short hop. 1 disables it.")]
        public float EarlyReleaseGravityMultiplier;
        [Tooltip("Milliseconds after walking off a ledge during which a jump is still honored.")]
        public int CoyoteMilliseconds;

        [Header("Feel (1 or 0 changes nothing)")]
        [Tooltip("Gravity multiplier while falling.")]
        public float FallGravityMultiplier;
        [Tooltip("While airborne and slower than this vertically, the apex gravity multiplier applies. 0 disables it.")]
        public float ApexSpeedThreshold;
        public float ApexGravityMultiplier;
        [Tooltip("Acceleration multiplier while airborne.")]
        public float AirControl;

        public static MovementNumbers Default => new MovementNumbers {
            TopSpeed = 9f, Acceleration = 120f, GroundedDeceleration = 60f, AirborneDeceleration = 30f, SnapInput = true,
            GroundingForce = 0.05f, SlopeStickDistance = 0.3f,
            JumpSpeed = 25f, Gravity = 110f, MaximumFallSpeed = 40f, EarlyReleaseGravityMultiplier = 3f, CoyoteMilliseconds = 100,
            FallGravityMultiplier = 1f, ApexSpeedThreshold = 0f, ApexGravityMultiplier = 1f, AirControl = 1f
        };
    }
}
