using UnityEngine;
using UnityEngine.Serialization;
using System.Collections;
using System.Collections.Generic;

namespace BBUnity.Movement {

    /// <summary>
    /// The side-view platforming body: it probes the world, lets <see cref="PlatformingMotor"/> work out the velocity and gives it to the
    /// rigidbody. Its numbers come from a <see cref="MovementProfileDefinition"/> and its layers from a <see cref="CollisionProfileDefinition"/>.
    /// </summary>
    [AddComponentMenu("BBUnity/Movement/Platforming Movement Controller")]
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public class PlatformingMovementController : MovementController {

        /*
         * The old fields, used only while no profile is assigned (the 6.5.movement-profiles migration copies them into assets).
         * Delete them, and BuildLegacyNumbers, once the migration has been applied everywhere.
         */

        [Header("Old settings (used until a profile is assigned)")]
        [SerializeField] private LayerMask _staticLayers;
        [SerializeField] private LayerMask _platformLayers;
        [SerializeField] private float _collisionDistance = 0.05f;
        [SerializeField, FormerlySerializedAs("_horizontalMaxmumSpeed")] private float _horizontalMaximumSpeed = 9.0f;
        [SerializeField] private float _horizontalAcceleration = 120.0f;
        [SerializeField] private float _horizontalGroundedDeceleration = 60.0f;
        [SerializeField, FormerlySerializedAs("_horizontalAirborneDeleration")] private float _horizontalAirborneDeceleration = 30.0f;
        [SerializeField] private bool _snapInputMovement = true;
        [SerializeField] private float _verticalGroundingForce = 0.05f;
        [SerializeField] private float _verticalJumpForce = 25.0f;
        [SerializeField] private float _verticalMaximumFallSpeed = 40.0f;
        [SerializeField] private float _verticalFallAcceleration = 110.0f;
        [SerializeField] private float _earlyJumpReleaseGravityModifier = 3;
        [SerializeField] private CoyoteTime _coyoteTime = new CoyoteTime();
        [SerializeField] private float _slopeStickDistance = 0.3f;

        [Header("State")]
        [SerializeField] private Vector2 _velocity;

        private Rigidbody2D _rigidbody;
        private CapsuleCollider2D _capsuleCollider;
        private readonly PlatformingMotor _motor = new PlatformingMotor();

        private bool _togglingPlatformCollisions = false;
        private readonly List<Collider2D> _ignoredPlatformColliders = new List<Collider2D>();
        private bool _standingOnPlatformOnly;

        public MovementState State {
            get { return _motor.State; }
        }

        public override Vector2 Velocity {
            get { return _motor.Velocity; }
        }

        /// <summary>The numbers the body moves with, before modifiers: the profile's, else the old fields'.</summary>
        public MovementNumbers Numbers {
            get { return Profile != null ? Profile.Numbers : BuildLegacyNumbers(); }
        }

        public LayerMask GroundLayers {
            get { return CollisionProfile != null ? CollisionProfile.Ground : _staticLayers; }
        }

        public LayerMask PlatformLayers {
            get { return CollisionProfile != null ? CollisionProfile.OneWayPlatform : _platformLayers; }
        }

        public float SkinDistance {
            get { return CollisionProfile != null ? CollisionProfile.SkinDistance : _collisionDistance; }
        }

        /*
         * Motion numbers other systems plan around (level generation decides what a player can jump to). World units and seconds.
         */

        /// <summary>The upward speed a jump starts with.</summary>
        public float JumpSpeed {
            get { return Numbers.JumpSpeed; }
        }

        /// <summary>The downward acceleration while airborne, used while rising as well as falling.</summary>
        public float AirborneGravity {
            get { return Numbers.Gravity; }
        }

        public float MaximumFallSpeed {
            get { return Numbers.MaximumFallSpeed; }
        }

        public float MaximumHorizontalSpeed {
            get { return Numbers.TopSpeed; }
        }

        /// <summary>The numbers the old fields describe: what the migration writes into a profile.</summary>
        public MovementNumbers BuildLegacyNumbers() {
            var numbers = MovementNumbers.Default;
            numbers.TopSpeed = _horizontalMaximumSpeed;
            numbers.Acceleration = _horizontalAcceleration;
            numbers.GroundedDeceleration = _horizontalGroundedDeceleration;
            numbers.AirborneDeceleration = _horizontalAirborneDeceleration;
            numbers.SnapInput = _snapInputMovement;
            numbers.GroundingForce = _verticalGroundingForce;
            numbers.SlopeStickDistance = _slopeStickDistance;
            numbers.JumpSpeed = _verticalJumpForce;
            numbers.Gravity = _verticalFallAcceleration;
            numbers.MaximumFallSpeed = _verticalMaximumFallSpeed;
            numbers.EarlyReleaseGravityMultiplier = _earlyJumpReleaseGravityModifier;
            numbers.CoyoteMilliseconds = _coyoteTime.ThresholdMilliseconds;
            return numbers;
        }

        public LayerMask LegacyGroundLayers => _staticLayers;
        public LayerMask LegacyPlatformLayers => _platformLayers;
        public float LegacySkinDistance => _collisionDistance;

        private void Awake() {
            _rigidbody = GetComponent<Rigidbody2D>() ?? throw new System.Exception("A 'Rigidbody' component is required");
            _capsuleCollider = GetComponent<CapsuleCollider2D>() ?? throw new System.Exception("A 'CapsuleCollider2D' component is required");
        }

        /// <summary>
        /// What the body asks for. <paramref name="jumpPressed"/> is the press (held until a step has seen it);
        /// <paramref name="jumpHeld"/> is whether the button is down.
        /// </summary>
        public void ApplyMovement(float horizontalMovement, bool jumpPressed = false, bool jumpHeld = false) {
            _motor.SetInput(horizontalMovement, jumpPressed, jumpHeld, Numbers.SnapInput);
        }

        /// <summary>
        /// Bypasses normal acceleration and deceleration to apply an exact horizontal velocity.
        /// Call ClearHorizontalVelocityOverride() to return to normal movement.
        /// </summary>
        public void SetHorizontalVelocityOverride(float velocity) {
            _motor.SetHorizontalVelocityOverride(velocity);
        }

        public void ClearHorizontalVelocityOverride() {
            _motor.ClearHorizontalVelocityOverride();
        }

        public void ApplyZeroHorizontalMovement() {
            _motor.ClearHorizontalInput();
            _rigidbody.linearVelocity = Vector3.zero;
            _rigidbody.angularVelocity = 0.0f;
        }

        /// <summary>
        /// True when only one-way platforms hold the body up, so dropping through would take it somewhere. False on solid ground and in
        /// the air: whatever asks for a drop can then treat the press as something else.
        /// </summary>
        public bool CanDropThroughPlatform {
            get { return _standingOnPlatformOnly; }
        }

        public void TogglePlatformCollision(int toggleBackAfter = 400) {
            if (_togglingPlatformCollisions) { return; }

            StartCoroutine(TogglePlatformCollisionsOver(toggleBackAfter));
        }

        // Ignores collision only against the platform colliders the body overlaps, not the whole layer, and always restores them,
        // even if the coroutine is stopped early.
        private IEnumerator TogglePlatformCollisionsOver(int waitTime) {
            _togglingPlatformCollisions = true;

            try {
                foreach (Collider2D platformCollider in Physics2D.OverlapCapsuleAll(_capsuleCollider.bounds.center, _capsuleCollider.size, _capsuleCollider.direction, 0, PlatformLayers)) {
                    Physics2D.IgnoreCollision(_capsuleCollider, platformCollider, true);
                    _ignoredPlatformColliders.Add(platformCollider);
                }

                yield return new WaitForSeconds(waitTime / 1000f);
            } finally {
                foreach (Collider2D platformCollider in _ignoredPlatformColliders) {
                    if (platformCollider != null) {
                        Physics2D.IgnoreCollision(_capsuleCollider, platformCollider, false);
                    }
                }

                _ignoredPlatformColliders.Clear();
                _togglingPlatformCollisions = false;
            }
        }

        // Plain transform.position would be overwritten by the next step's velocity, so the rigidbody moves too.
        protected override void OnWarp(Vector2 position, bool keepMomentum) {
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            _rigidbody.position = position;

            if (!keepMomentum) {
                _rigidbody.linearVelocity = Vector2.zero;
                _rigidbody.angularVelocity = 0.0f;
                _motor.Stop();
                _velocity = Vector2.zero;
                ClearHorizontalVelocityOverride();
            }

            Physics2D.SyncTransforms();
        }

        public override bool IsGroundedForAbilities {
            get { return _motor.CanJumpFromGround(Numbers); }
        }

        protected override void KeepMomentum(float share) {
            _motor.ScaleHorizontalVelocity(share);
        }

        protected override void Step(float delta) {
            // A frozen body (hit stop) neither moves nor builds up velocity.
            if (delta <= 0f) {
                _rigidbody.linearVelocity = Vector2.zero;
                return;
            }

            MovementNumbers numbers = Modifiers.Apply(Numbers);
            MovementContacts contacts = Probe(numbers);
            // Physics adds its own gravity after the velocity is set, which an ability holding the height has to cancel.
            float lift = 0f;

            if (ActiveImpulse.IsActive) {
                _velocity = _motor.StepForced(numbers, contacts, delta, ActiveImpulse.Step(delta));
            } else {
                float slopeGravity = -Physics2D.gravity.y * _rigidbody.gravityScale;
                MovementAbilities abilities = Abilities;
                Jump jump = abilities.Find<Jump>();
                bool canAirJump = jump != null && Allows(MovementPermissions.Abilities) && abilities.Check(jump, contacts.Ground) == AbilityUse.Ready;

                var motorAbilities = new MotorAbilities {
                    AirJumps = canAirJump ? jump.AirJumps : 0,
                    AirJumpScale = canAirJump ? jump.AirJumpScale : 0f,
                    WalkingOffUsesJump = canAirJump && jump.WalkingOffUsesJump,
                    Active = abilities.Step(delta, contacts.Ground, out float endMomentum)
                };

                if (motorAbilities.Active.OwnsVertical && _rigidbody.bodyType == RigidbodyType2D.Dynamic) { lift = slopeGravity * Time.fixedDeltaTime; }

                _velocity = _motor.Step(numbers, contacts, delta, slopeGravity, Allows(MovementPermissions.Horizontal), Allows(MovementPermissions.Jump), motorAbilities);

                if (_motor.AirJumpedThisStep) { abilities.Spend(jump); }
                if (endMomentum != 1f) { _motor.ScaleHorizontalVelocity(endMomentum); }
                _velocity = _motor.Velocity;
            }

            // The rigidbody moves in global time, so a body running slow or fast is given that share of its velocity.
            float pace = delta / Time.fixedDeltaTime;
            _rigidbody.linearVelocity = (_velocity + Modifiers.ExtraVelocity) * pace + Vector2.up * lift;

            Publish();
        }

        private void Publish() {
            var model = Model;
            if (model == null || !Game.HasSession) { return; }
            if (_motor.JumpedThisStep) { Game.Events.Publish(new Jumped(model.Id)); }
            if (_motor.State.HasLanded) { Game.Events.Publish(new Landed(model.Id, _motor.LandingSpeed)); }
        }

        private MovementContacts Probe(in MovementNumbers numbers) {
            bool previousQueriesStartInColliders = Physics2D.queriesStartInColliders;
            Physics2D.queriesStartInColliders = false;

            float skin = SkinDistance;
            float groundDistance = _motor.GroundProbeDistance(numbers, skin);
            Vector2 center = _capsuleCollider.bounds.center;

            RaycastHit2D groundStaticHit = Physics2D.CapsuleCast(center, _capsuleCollider.size, _capsuleCollider.direction, 0, Vector2.down, groundDistance, GroundLayers);
            RaycastHit2D groundPlatformHit = Physics2D.CapsuleCast(center, _capsuleCollider.size, _capsuleCollider.direction, 0, Vector2.down, groundDistance, PlatformLayers);
            bool ceiling = Physics2D.CapsuleCast(center, _capsuleCollider.size, _capsuleCollider.direction, 0, Vector2.up, skin, GroundLayers);

            Physics2D.queriesStartInColliders = previousQueriesStartInColliders;

            // Casts see colliders whose collision with the body is ignored, so a platform being dropped through is discounted here.
            if (groundPlatformHit && _ignoredPlatformColliders.Contains(groundPlatformHit.collider)) { groundPlatformHit = default; }

            _standingOnPlatformOnly = groundPlatformHit && !groundStaticHit;

            var contacts = new MovementContacts { Ground = groundStaticHit || groundPlatformHit, Ceiling = ceiling, GroundNormal = Vector2.up };
            if (groundStaticHit) { contacts.GroundNormal = groundStaticHit.normal; }
            else if (groundPlatformHit) { contacts.GroundNormal = groundPlatformHit.normal; }
            return contacts;
        }
    }
}
