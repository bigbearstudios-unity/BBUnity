using System;
using UnityEngine;

namespace BBUnity.Identity {
    /// <summary>
    /// The base of every scene component that has a persistent identity: <c>Entity</c>, <c>Level</c>, <c>LevelRoom</c>
    /// and the level nodes. It holds the id, an optional readable override and the persistence mode, and registers with
    /// the <see cref="IdentityRegistry"/> while it is enabled.
    /// <para>
    /// The id is blank on prefab assets, so instances never share one; the editor assigns it when a scene is saved
    /// (<c>BBUnity &gt; Identity &gt; Assign Missing IDs</c>). A subclass that needs <c>OnEnable</c> or
    /// <c>OnDisable</c> overrides them and calls the base.
    /// </para>
    /// </summary>
    public abstract class UniqueBehaviour : MonoBehaviour, IIdentified {

        [SerializeField, Tooltip("The generated id. Assigned in the editor; leave it blank on prefabs.")]
        private UniqueId _uniqueId; // Not named _id: subclasses already have their own serialized fields of that name, and Unity rejects a repeated name.

        [SerializeField, Tooltip("A readable id that replaces the generated one, such as base.boss_dracula. Leave blank to use the generated id.")]
        private string _overrideKey;

        [SerializeField, Tooltip("How much of this object the save keeps.")]
        private PersistenceMode _persistence;

        [NonSerialized] private UniqueId _resolved;
        [NonSerialized] private string _resolvedFor;
        [NonSerialized] private IdentityRegistry _registry;

        /// <summary>The override if one is set and valid, otherwise the generated id. Invalid until an id is assigned.</summary>
        public UniqueId Id {
            get {
                if (string.IsNullOrEmpty(_overrideKey)) return _uniqueId;
                if (!ReferenceEquals(_resolvedFor, _overrideKey)) {
                    _resolvedFor = _overrideKey;
                    try {
                        _resolved = UniqueId.Parse(_overrideKey);
                    } catch (ArgumentException) {
                        _resolved = default;
                    }
                }
                return _resolved.IsValid ? _resolved : _uniqueId;
            }
        }

        /// <summary>The generated id, ignoring any override.</summary>
        public UniqueId GeneratedId => _uniqueId;

        public string OverrideKey => _overrideKey;

        public PersistenceMode Persistence {
            get { return _persistence; }
            set { _persistence = value; }
        }

        /// <summary>True once the object has an id of its own, generated or overridden.</summary>
        public bool HasId => Id.IsValid;

        /// <summary>
        /// Sets the generated id, for a spawner or a test. In the editor, use the assign command, which records the
        /// change for undo and for prefab overrides. Re-registers if the object is enabled.
        /// </summary>
        public void AssignId(UniqueId id) {
            Unregister();
            _uniqueId = id;
            if (isActiveAndEnabled) Register();
        }

        protected virtual void OnEnable() {
            Register();
        }

        protected virtual void OnDisable() {
            Unregister();
        }

        /// <summary>
        /// Whether this component registers itself under its id while enabled. An <c>Entity</c> that hosts an
        /// <c>EntityModel</c> returns false, because the model is what the registry holds for that id.
        /// </summary>
        protected virtual bool RegistersItself => true;

        /// <summary>Applies a change to <see cref="RegistersItself"/>: registers or unregisters to match.</summary>
        protected void RefreshRegistration() {
            Unregister();
            if (isActiveAndEnabled) Register();
        }

        private void Register() {
            var registry = IdentityRegistry.Current;
            if (registry == null || !HasId || !RegistersItself) return;
            if (registry.Register(this)) _registry = registry;
        }

        /// <summary>Removes this component from the registry it registered with, if any.</summary>
        protected void Unregister() {
            if (_registry == null) return;
            _registry.Unregister(this);
            _registry = null;
        }
    }
}
