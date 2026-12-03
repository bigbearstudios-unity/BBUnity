using UnityEngine;
using BBUnity.Movement.Internal;

namespace BBUnity.Movement {

    /// <summary>What the probes found around the body this step.</summary>
    public struct MovementContacts {
        public bool Ground;
        public Vector2 GroundNormal;
        public bool Ceiling;
    }

    /// <summary>What the body's abilities change in one step. The default changes nothing.</summary>
    public struct MotorAbilities {
        /// <summary>Extra jumps allowed before touching the ground again.</summary>
        public int AirJumps;
        /// <summary>An extra jump's speed as a share of the profile's jump speed.</summary>
        public float AirJumpScale;
        /// <summary>Leaving a ledge without jumping spends one extra jump.</summary>
        public bool WalkingOffUsesJump;
        /// <summary>The running ability's say over the velocity.</summary>
        public AbilityStep Active;
    }

    /// <summary>
    /// The side-view platforming maths with no scene objects: given what the body asks for, what it touches and the step's length, it works
    /// out the velocity. The component probes the world, calls <see cref="Step"/> and gives the velocity to the rigidbody.
    /// </summary>
    public sealed class PlatformingMotor {

        private readonly MovementState _state = new MovementState();
        private readonly InputState _input = new InputState();
        private readonly CoyoteTime _coyoteTime = new CoyoteTime();

        private Vector2 _velocity;
        private Vector2 _groundNormal = Vector2.up;

        // True from the moment a jump leaves the ground until its ascent ends (apex or landing): only that upward movement can be cut short.
        private bool _isJumpAscent;
        private bool _earlyJumpReleaseActive;
        private bool _justJumped;

        // Extra jumps taken since the ground, and whether the body left it by jumping.
        private int _airJumpsUsed;
        private bool _leftByJumping;

        private bool _overrideActive;
        private float _overrideValue;

        public MovementState State => _state;
        public Vector2 Velocity => _velocity;

        /// <summary>True in the step a jump started.</summary>
        public bool JumpedThisStep { get; private set; }

        /// <summary>True in the step an extra jump started.</summary>
        public bool AirJumpedThisStep { get; private set; }

        /// <summary>True while a jump from here would still count as a jump from the ground.</summary>
        public bool CanJumpFromGround(in MovementNumbers numbers) {
            return _state.IsGrounded || _coyoteTime.IsAvailable(numbers.CoyoteMilliseconds);
        }

        public void ScaleHorizontalVelocity(float share) {
            _velocity.x *= share;
            _state.SetVelocity(_velocity);
        }

        /// <summary>How fast the body was falling when it landed this step, else 0.</summary>
        public float LandingSpeed { get; private set; }

        /// <summary>The input for the coming steps. A jump press is held until a step has seen it.</summary>
        public void SetInput(float horizontal, bool jumpPressed, bool jumpHeld, bool snap) {
            _input.SetHorizontalMovement(horizontal, snap);
            _input.SetJump(jumpPressed, jumpHeld);
        }

        public void ClearHorizontalInput() {
            _input.SetHorizontalMovement(0f, false);
        }

        public void SetHorizontalVelocityOverride(float velocity) {
            _overrideActive = true;
            _overrideValue = velocity;
        }

        public void ClearHorizontalVelocityOverride() {
            _overrideActive = false;
            _overrideValue = 0f;
        }

        /// <summary>Drops all momentum.</summary>
        public void Stop() {
            _velocity = Vector2.zero;
            _state.SetVelocity(_velocity);
        }

        /// <summary>The ground probe's length: longer while grounded and moving, so the floor falling away on a slope does not lose the ground.</summary>
        public float GroundProbeDistance(in MovementNumbers numbers, float skin) {
            // Not while rising: right after a jump the body is still within the longer range of the floor.
            if (_state.IsGrounded && Mathf.Abs(_velocity.x) > float.Epsilon && _velocity.y <= numbers.GroundingForce + float.Epsilon) {
                return skin + numbers.SlopeStickDistance;
            }
            return skin;
        }

        /// <param name="numbers">The numbers for this step, modifiers applied.</param>
        /// <param name="slopeGravity">The downward speed per second that physics gravity would add, countered on a slope when standing still.</param>
        public Vector2 Step(in MovementNumbers numbers, in MovementContacts contacts, float delta, float slopeGravity, bool allowHorizontal = true, bool allowJump = true,
                MotorAbilities abilities = default) {
            JumpedThisStep = false;
            AirJumpedThisStep = false;
            LandingSpeed = 0f;

            var fallSpeed = Mathf.Max(0f, -_velocity.y);
            GatherContacts(numbers, contacts, delta);
            if (_state.HasLanded) LandingSpeed = fallSpeed;

            ApplyJump(numbers, allowJump, abilities);

            if (abilities.Active.OwnsHorizontal) {
                _velocity.x = abilities.Active.Velocity.x;
            } else {
                ApplyHorizontal(numbers, delta, allowHorizontal);
            }

            if (abilities.Active.OwnsVertical) {
                _velocity.y = abilities.Active.Velocity.y;
                _isJumpAscent = false;
                _earlyJumpReleaseActive = false;
            } else {
                ApplyGravity(numbers, delta);
                ApplySlope(delta, slopeGravity);
            }

            _state.SetVelocity(_velocity);
            return _velocity;
        }

        /// <summary>A step moved by an impulse: the push owns the velocity, and input and gravity wait. A jump pressed during it is dropped.</summary>
        public Vector2 StepForced(in MovementNumbers numbers, in MovementContacts contacts, float delta, Vector2 displacement) {
            JumpedThisStep = false;
            AirJumpedThisStep = false;
            LandingSpeed = 0f;

            GatherContacts(numbers, contacts, delta);
            _input.ConsumeJumpRequest();
            _isJumpAscent = false;
            _earlyJumpReleaseActive = false;
            _coyoteTime.Reset();

            _velocity = delta > 0f ? displacement / delta : Vector2.zero;
            _state.SetVelocity(_velocity);
            return _velocity;
        }

        private void GatherContacts(in MovementNumbers numbers, in MovementContacts contacts, float delta) {
            _coyoteTime.Advance(delta);
            _state.SetCollisionState(up: contacts.Ceiling, down: contacts.Ground);
            _groundNormal = contacts.Ground ? contacts.GroundNormal : Vector2.up;

            if (_state.IsHittingHead) {
                _velocity.y = Mathf.Min(0, _velocity.y);
            }

            if (_state.IsGrounded && !_justJumped) {
                _isJumpAscent = false;
                _earlyJumpReleaseActive = false;
                _airJumpsUsed = 0;
                _leftByJumping = false;
                _coyoteTime.Reset();
            } else if (_state.HasBecomeAirborne) {
                // Only walking off a ledge opens the grace window; a jump leaves the ground on purpose.
                if (!_justJumped) _coyoteTime.Start();
            }

            _justJumped = false;
        }

        private void ApplyJump(in MovementNumbers numbers, bool allowJump, in MotorAbilities abilities) {
            if (!_input.JumpRequested) return;

            if (allowJump && CanJumpFromGround(numbers)) {
                Jump(numbers.JumpSpeed);
                _leftByJumping = true;
            } else if (allowJump) {
                var spent = _airJumpsUsed + (abilities.WalkingOffUsesJump && !_leftByJumping ? 1 : 0);
                if (spent < abilities.AirJumps) {
                    Jump(numbers.JumpSpeed * abilities.AirJumpScale);
                    _airJumpsUsed++;
                    AirJumpedThisStep = true;
                }
            }

            // Acted on or not, this press is spent: one that could not be honored must not fire on a later landing.
            _input.ConsumeJumpRequest();
        }

        private void Jump(float speed) {
            _velocity.y = speed;
            _coyoteTime.Reset();
            _justJumped = true;
            JumpedThisStep = true;
            _isJumpAscent = true;
            _earlyJumpReleaseActive = false;
        }

        private void ApplyHorizontal(in MovementNumbers numbers, float delta, bool allowHorizontal) {
            if (_overrideActive) {
                _velocity.x = _overrideValue;
                return;
            }

            if (allowHorizontal && _input.HasHorizontalMovement) {
                var acceleration = _state.IsGrounded ? numbers.Acceleration : numbers.Acceleration * numbers.AirControl;
                _velocity.x = Mathf.MoveTowards(_velocity.x, _input.HorizontalMovement * numbers.TopSpeed, acceleration * delta);
            } else {
                var deceleration = _state.IsGrounded ? numbers.GroundedDeceleration : numbers.AirborneDeceleration;
                _velocity.x = Mathf.MoveTowards(_velocity.x, 0, deceleration * delta);
            }
        }

        private void ApplyGravity(in MovementNumbers numbers, float delta) {
            if (_state.IsGrounded && _velocity.y <= 0.0f) {
                _velocity.y = numbers.GroundingForce;
                return;
            }

            var gravity = numbers.Gravity;
            if (numbers.ApexSpeedThreshold > 0f && !_state.IsGrounded && Mathf.Abs(_velocity.y) < numbers.ApexSpeedThreshold) {
                gravity *= numbers.ApexGravityMultiplier;
            }

            if (_velocity.y <= 0) {
                // The ascent is over: nothing left to cut short.
                _isJumpAscent = false;
                _earlyJumpReleaseActive = false;
                gravity *= numbers.FallGravityMultiplier;
            } else if (_isJumpAscent && !_input.JumpHeld) {
                // Latched, so pressing again mid-air does not hand the height back.
                _earlyJumpReleaseActive = true;
            }

            if (_earlyJumpReleaseActive) gravity *= numbers.EarlyReleaseGravityMultiplier;

            _velocity.y = Mathf.MoveTowards(_velocity.y, -numbers.MaximumFallSpeed, gravity * delta);
        }

        private void ApplySlope(float delta, float slopeGravity) {
            // Not when airborne, on flat ground or jumping this step (a jump keeps its full vertical speed).
            if (!_state.IsGrounded || _groundNormal == Vector2.up || _justJumped) return;

            if (Mathf.Abs(_velocity.x) < float.Epsilon) {
                _velocity.x = 0f;
                _velocity.y = slopeGravity * delta;
                return;
            }

            // The unit vector along the slope in +x. On flat ground it is (1, 0).
            var slopeRight = new Vector2(_groundNormal.y, -_groundNormal.x);
            var speed = Mathf.Abs(_velocity.x);
            var direction = _velocity.x > 0 ? 1 : -1;
            _velocity = slopeRight * (speed * direction);
        }
    }
}
