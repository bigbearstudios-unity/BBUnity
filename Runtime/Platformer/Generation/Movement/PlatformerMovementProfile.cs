using System;

using UnityEngine;

namespace BBUnity.Platformer.Generation.Movement {

    /// <summary>
    /// What the player can do, measured in grid cells and seconds: how fast it jumps and runs and
    /// how big its body is. Level generation plans around it — how high a platform can be, how
    /// wide a gap — so a generated level is always one this player can finish.
    /// </summary>
    [Serializable]
    public struct PlatformerMovementProfile {

        [SerializeField, Min(0.01f), Tooltip("Upward speed at the start of a jump, in cells per second.")]
        private float _jumpSpeed;

        [SerializeField, Min(0.01f), Tooltip("Downward acceleration while airborne, in cells per second squared.")]
        private float _gravity;

        [SerializeField, Min(0.01f), Tooltip("Top running speed, in cells per second.")]
        private float _runSpeed;

        [SerializeField, Min(0.01f), Tooltip("Top falling speed, in cells per second.")]
        private float _maxFallSpeed;

        [SerializeField, Min(1), Tooltip("Width of the player's body, in cells.")]
        private int _bodyWidth;

        [SerializeField, Min(1), Tooltip("Height of the player's body, in cells.")]
        private int _bodyHeight;

        [Header("Abilities (0 for none)")]
        [SerializeField, Min(0), Tooltip("Extra jumps in the air.")]
        private int _airJumps;

        [SerializeField, Min(0f), Tooltip("An extra jump's speed as a share of the jump speed.")]
        private float _airJumpScale;

        [SerializeField, Min(0f), Tooltip("How far a dash usable in the air carries the body, in cells.")]
        private float _dashDistance;

        [SerializeField, Min(0f), Tooltip("How long that dash lasts, in seconds.")]
        private float _dashSeconds;

        public int AirJumps {
            get { return _airJumps; }
        }

        public float AirJumpScale {
            get { return _airJumpScale; }
        }

        public float DashDistance {
            get { return _dashDistance; }
        }

        public float DashSeconds {
            get { return _dashSeconds; }
        }

        public bool HasAirDash {
            get { return _dashDistance > 0f && _dashSeconds > 0f; }
        }

        /// <summary>This profile with what abilities add, given in world units.</summary>
        public PlatformerMovementProfile With(in ReachContribution reach, float cellSize) {
            PlatformerMovementProfile profile = this;
            profile._airJumps = reach.AirJumps;
            profile._airJumpScale = reach.AirJumpScale;
            profile._dashDistance = reach.DashDistance / Mathf.Max(0.01f, cellSize);
            profile._dashSeconds = reach.DashSeconds;
            return profile;
        }

        public PlatformerMovementProfile(float jumpSpeed, float gravity, float runSpeed, float maxFallSpeed, int bodyWidth, int bodyHeight) {
            _jumpSpeed = jumpSpeed;
            _gravity = gravity;
            _runSpeed = runSpeed;
            _maxFallSpeed = maxFallSpeed;
            _bodyWidth = bodyWidth;
            _bodyHeight = bodyHeight;
            _airJumps = 0;
            _airJumpScale = 0f;
            _dashDistance = 0f;
            _dashSeconds = 0f;
        }

        /// <summary>Roughly the default PlatformingMovementController at one unit per cell.</summary>
        public static PlatformerMovementProfile Default {
            get { return new PlatformerMovementProfile(25f, 110f, 9f, 40f, 1, 2); }
        }

        public float JumpSpeed {
            get { return _jumpSpeed; }
        }

        public float Gravity {
            get { return _gravity; }
        }

        public float RunSpeed {
            get { return _runSpeed; }
        }

        public float MaxFallSpeed {
            get { return _maxFallSpeed; }
        }

        public int BodyWidth {
            get { return Mathf.Max(1, _bodyWidth); }
        }

        public int BodyHeight {
            get { return Mathf.Max(1, _bodyHeight); }
        }

        /// <summary>How high a full jump rises, in cells, with every extra jump taken at the top of the one before.</summary>
        public float MaxJumpHeight {
            get {
                float jump = _jumpSpeed * _jumpSpeed / (2f * _gravity);
                return jump * (1f + _airJumps * _airJumpScale * _airJumpScale);
            }
        }

        /// <summary>How far a full jump travels across level ground at top speed, in cells, with every ability used.</summary>
        public float MaxJumpDistance {
            get {
                float rising = _jumpSpeed / _gravity * (1f + _airJumps * _airJumpScale);
                float falling = Mathf.Sqrt(2f * MaxJumpHeight / _gravity);
                float distance = _runSpeed * (rising + falling);
                if (HasAirDash) { distance += Mathf.Max(0f, _dashDistance - _runSpeed * _dashSeconds); }
                return distance;
            }
        }
    }
}
