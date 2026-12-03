using System;
using UnityEngine;
using BBUnity.Entities.Building;
using BBUnity.Identity;


namespace BBUnity.Entities {

    /// <summary>
    /// The base class for all Entities — never added directly (see Entity2D/Entity3D for the
    /// concrete, addable variants). Abstract rather than merely conventionally-base-class, so
    /// Unity itself keeps it out of the Add Component menu and off the "new" surface.
    /// <para>
    /// An Entity is the optional view of an <see cref="EntityModel"/>: the model holds the entity's state and the
    /// Entity gives it a place in the scene. An Entity with no model behaves as it always did, at the normal pace.
    /// </para>
    /// </summary>
    public abstract class Entity : UniqueBehaviour, ITimeScaled {

        [SerializeField, Tooltip("The EntityDefinition this entity was last built from, if any — lets the entity-building inspector show what's here and rebuild after the preset changes, rather than forgetting the moment the Inspector closes.")]
        private EntityDefinition _sourcePreset;

        [SerializeField, Tooltip("Creates this entity's model (its statistics, tags and factions) from the Source Definition when the entity wakes inside a running session. Turn it off for an entity that is given a model by other code, or that needs none.")]
        private bool _createModel = true;

        [NonSerialized] private EntityModel _model;
        [NonSerialized] private bool _modelEnded;
        [NonSerialized] private bool _ownsModel;

        public EntityDefinition SourceDefinition {
            get { return _sourcePreset; }
            set { _sourcePreset = value; }
        }

        /// <summary>The model this entity shows, or null if it has none.</summary>
        public EntityModel Model => _model;

        /// <summary>The model's time scale (hit stop, slow effects), or 1 with no model.</summary>
        public float TimeScale => _model != null ? _model.TimeScale : 1f;

        // The registry holds the model under this id, so the view steps aside while it has one, and after the model
        // has ended (the entity was despawned) until the object is enabled again for a new entity.
        protected override bool RegistersItself => _model == null && !_modelEnded;

        protected override void OnEnable() {
            _modelEnded = false;
            base.OnEnable();
        }

        protected virtual void Awake() {
            EnsureModel();
        }

        protected virtual void OnDestroy() {
            // A model this entity made for itself goes with it; one it was given belongs to whoever made it.
            if (_ownsModel && _model != null) _model.Destroy();
        }

        /// <summary>
        /// Gives the entity its model if it should have one and has none yet: creates it from the Source Definition under the
        /// session's lifetime, giving the entity a new id first if it has none (a spawned entity). Returns the model, or null
        /// when the entity is not to have one or there is no session running. Safe to call again; controllers call it so they
        /// do not depend on which component wakes first.
        /// </summary>
        public EntityModel EnsureModel() {
            if (_model != null || !_createModel || !Application.isPlaying) return _model;
            if (_modelEnded || !Game.HasSession) return _model;
            var session = Game.Session;
            if (session.IsEnded) return null;
            if (!HasId) AssignId(UniqueId.New());
            var model = CreateModel(session.Lifetime, session.Clock, session.Identities);
            _ownsModel = true;
            return model;
        }

        /// <summary>
        /// Shows <paramref name="model"/> in this view. The builder calls it after it creates the model from the
        /// definition. The model's lifetime ending (despawn) detaches the view again.
        /// </summary>
        public void Attach(EntityModel model) {
            if (model == null) throw new ArgumentNullException(nameof(model));
            if (!model.IsAlive) throw new ArgumentException("The model has already been destroyed.", nameof(model));
            if (_model == model) return;
            if (_model != null) Detach();
            _model = model;
            _modelEnded = false;
            _ownsModel = false;
            model.SetView(this);
            RefreshRegistration();
        }

        /// <summary>Stops showing the model. The model stays alive, now with no view.</summary>
        public void Detach() {
            if (_model == null) return;
            _model.SetView(null);
            // The model is still alive and still holds the id in the registry, so the view must not take it.
            _modelEnded = true;
            _model = null;
            _ownsModel = false;
            RefreshRegistration();
        }

        /// <summary>
        /// Creates a model for this entity from its id and definition, registers it and attaches it. For entities
        /// placed in a scene that have no model yet. The entity must already have an id.
        /// </summary>
        /// <param name="tagRegistry">The tag numbering, or null to use the game's when there is a root.</param>
        public EntityModel CreateModel(Lifetime parentLifetime, GameClock clock, IdentityRegistry registry, BBUnity.Tags.TagRegistry tagRegistry = null) {
            if (!HasId) throw new InvalidOperationException("Assign an id to '" + name + "' before creating its model.");
            if (_model != null) throw new InvalidOperationException("'" + name + "' already has a model.");
            Unregister();   // free the id before the model takes it
            if (tagRegistry == null && Game.HasRoot) tagRegistry = Game.Tags;
            var model = new EntityModel(Id, _sourcePreset, parentLifetime, clock, registry, tagRegistry, Game.HasRoot ? Game.Events : null, Game.HasSession ? Game.Session.Entities : null, Game.HasSession ? Game.Session.Ticks : null, Game.HasSession ? Game.Session.Random : null);
            Attach(model);
            return model;
        }

        internal void OnModelEnded(EntityModel model) {
            if (_model != model) return;
            _model = null;
            _modelEnded = true;
            if (this != null) RefreshRegistration();
        }

        /*
         * The lifecycle functions which are called for each entity
         * Note - These are not your standard Unity calls, but are called
         * as part of those methods which are used by the base Characters
         */
        // protected virtual void OnAwake() { }
        // protected virtual void OnStart() { }
        // protected virtual void OnUpdate() { }
    }
}
