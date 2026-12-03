using UnityEngine;
using BBUnity.Entities;
using BBUnity.Identity;

namespace BBUnity.Movement {

    /// <summary>
    /// The contract every moving body fulfills, so states, the Player's controller, levels and combat can move it without knowing how it
    /// moves (<c>Movement and Physics.md</c>). The side-view platformer body is the first implementation. It holds what every body shares:
    /// its profiles, permissions, modifiers, impulses and its place in the movement service's step.
    /// <para>
    /// With no session (a scene run on its own) it steps from <c>FixedUpdate</c> instead.
    /// </para>
    /// </summary>
    public abstract class MovementController : EntityController, IMover, IImpulseReceiver {

        [Header("Profiles")]
        [SerializeField, Tooltip("The numbers this body moves with. Without one, the controller's own old fields are used (run the 6.5 migration).")]
        private MovementProfileDefinition _profile;
        [SerializeField, Tooltip("The layers this body collides with. Without one, the controller's own old fields are used.")]
        private CollisionProfileDefinition _collisionProfile;

        private readonly MovementModifiers _modifiers = new MovementModifiers();
        private readonly ImpulseRun _impulse = new ImpulseRun();
        private readonly MovementAbilities _abilities = new MovementAbilities();
        private MovementProfileDefinition _grantedFrom;
        private GameSession _session;
        private Entity _entity;

        public MovementProfileDefinition Profile {
            get { return _profile; }
            set { _profile = value; }
        }

        public CollisionProfileDefinition CollisionProfile {
            get { return _collisionProfile; }
            set { _collisionProfile = value; }
        }

        /// <summary>What states allow right now. Modifiers can lock more; see <see cref="Allows"/>.</summary>
        public MovementPermissions Permissions { get; set; } = MovementPermissions.All;

        public MovementModifiers Modifiers => _modifiers;

        /// <summary>True when the permission is given and no modifier locks it.</summary>
        public bool Allows(MovementPermissions permission) {
            return (Permissions & ~_modifiers.Locks & permission) == permission;
        }

        // The source the profile's own abilities are granted under, so a changed profile takes them back.
        private static readonly UniqueId ProfileSource = UniqueId.FromKey("bbunity.movement.profile");

        /// <summary>What the body can do: its profile's abilities and whatever else has been granted.</summary>
        public MovementAbilities Abilities {
            get {
                _abilities.Entity = Model;
                _abilities.Events = Game.HasSession ? Game.Events : null;
                if (_grantedFrom != _profile) {
                    _grantedFrom = _profile;
                    _abilities.Revoke(ProfileSource);
                    if (_profile != null) {
                        foreach (var ability in _profile.Abilities) {
                            if (ability != null) _abilities.Grant(ability, ProfileSource);
                        }
                    }
                }
                return _abilities;
            }
        }

        /// <summary>Whether a ground ability may start. A body without ground is always on it.</summary>
        public virtual bool IsGroundedForAbilities => true;

        /// <summary>Starts a granted ability, if permissions and its own rules allow. A body being pushed cannot.</summary>
        public bool TryStartAbility(MovementAbilityDefinition ability, Vector2 direction) {
            if (ability == null || IsForced || !Allows(MovementPermissions.Abilities)) return false;
            return Abilities.TryStart(ability, direction, IsGroundedForAbilities);
        }

        /// <summary>Ends the ability if it is the one running; with none given, ends whatever is running.</summary>
        public void StopAbility(MovementAbilityDefinition ability = null) {
            if (ability != null && !Abilities.IsActive(ability)) return;
            var momentum = Abilities.Stop();
            if (momentum != 1f) KeepMomentum(momentum);
        }

        /// <summary>Scales the body's horizontal speed, as an ability ends.</summary>
        protected virtual void KeepMomentum(float share) { }

        /// <summary>The body's current velocity.</summary>
        public abstract Vector2 Velocity { get; }

        /// <summary>
        /// Moves the body to <paramref name="position"/> instantly, for spawning at a spawn node or crossing a scene transition. By default
        /// all momentum ends.
        /// </summary>
        public void Warp(Vector2 position, WarpOptions options = default) {
            Vector2 from = transform.position;
            _abilities.Stop();
            if (!options.KeepMomentum) _impulse.Cancel();
            OnWarp(position, options.KeepMomentum);
            var model = Model;
            if (model != null && Game.HasSession) Game.Events.Publish(new EntityWarped(model.Id, from, position, !options.NoCameraCut));
        }

        protected abstract void OnWarp(Vector2 position, bool keepMomentum);

        public bool IsForced => _impulse.IsActive;

        public void AddImpulse(in Impulse impulse) {
            // A push interrupts whatever the body was doing.
            _abilities.Stop();
            _impulse.Start(impulse);
        }

        /// <summary>The impulse in progress, for the body to move by.</summary>
        protected ImpulseRun ActiveImpulse => _impulse;

        /// <summary>The entity's model, or null for a body with no entity.</summary>
        protected EntityModel Model {
            get {
                if (_entity == null) _entity = GetComponent<Entity>();
                return _entity != null ? _entity.Model : null;
            }
        }

        /// <summary>One movement step, in the entity's own seconds.</summary>
        protected abstract void Step(float delta);

        public void StepMovement(float delta) {
            var model = Model;
            var scaled = model != null ? delta * model.TimeScale : delta;
            _modifiers.Step(scaled);
            Step(scaled);
        }

        private bool IsServiced => _session != null && !_session.IsEnded;

        protected virtual void OnEnable() {
            Register();
        }

        protected virtual void Start() {
            if (!IsServiced) Register();
        }

        protected virtual void OnDisable() {
            if (IsServiced) _session.Movement.Unregister(this);
            _session = null;
        }

        protected virtual void FixedUpdate() {
            if (!IsServiced) StepMovement(Time.fixedDeltaTime);
        }

        private void Register() {
            if (!isActiveAndEnabled || !Game.HasSession) return;
            _session = Game.Session;
            _session.Movement.Register(this);
        }
    }
}
