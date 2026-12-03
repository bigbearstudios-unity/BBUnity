using System;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Entities {

    /// <summary>
    /// A reference to an entity that may not be loaded: its id, and the model when it is known. Nothing outside an
    /// entity's own lifetime holds a raw model or view; it holds one of these and resolves it when needed
    /// (Architecture Decisions §3). Resolving returns nothing, and never throws, when the entity is not loaded or
    /// has been destroyed.
    /// </summary>
    [Serializable]
    public struct EntityRef : IEquatable<EntityRef> {

        [SerializeField] private UniqueId _id;
        [NonSerialized] private EntityModel _model;

        public EntityRef(UniqueId id) {
            _id = id;
            _model = null;
        }

        public EntityRef(EntityModel model) {
            if (model == null) throw new ArgumentNullException(nameof(model));
            _id = model.Id;
            _model = model;
        }

        public UniqueId Id => _id;

        /// <summary>True when the reference names no entity.</summary>
        public bool IsNull => !_id.IsValid;

        /// <summary>The live model: the cached one if it is still alive, otherwise whatever the registry holds under the id.</summary>
        public bool TryGet(IdentityRegistry registry, out EntityModel model) {
            if (_model != null && _model.IsAlive) {
                model = _model;
                return true;
            }
            model = registry != null && _id.IsValid ? registry.Find<EntityModel>(_id) : null;
            return model != null;
        }

        /// <summary>The view of the live entity, if it has one. A data-only entity has none.</summary>
        public bool TryGetView(IdentityRegistry registry, out Entity view) {
            EntityModel model;
            view = TryGet(registry, out model) ? model.View : null;
            return view != null;
        }

        public bool Equals(EntityRef other) { return _id.Equals(other._id); }
        public override bool Equals(object obj) { return obj is EntityRef other && Equals(other); }
        public override int GetHashCode() { return _id.GetHashCode(); }
        public static bool operator ==(EntityRef a, EntityRef b) { return a.Equals(b); }
        public static bool operator !=(EntityRef a, EntityRef b) { return !a.Equals(b); }

        public override string ToString() { return IsNull ? "EntityRef(none)" : "EntityRef(" + _id + ")"; }
    }
}
