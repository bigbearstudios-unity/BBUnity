using System.Collections.Generic;
using BBUnity.Entities;
using BBUnity.Identity;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.StatusEffects {

    /// <summary>
    /// The thin host of an entity's <see cref="StatusEffectState"/> on a GameObject: one place for scripts, hazards and the HUD to
    /// apply, remove and ask about effects. It holds no rules; they live in the state, which works with no scene at all. An entity
    /// with no model (not built yet) cannot be affected: applying does nothing and returns null.
    /// </summary>
    [AddComponentMenu("BBUnity/StatusEffects/Status Effect Controller")]
    public class StatusEffectController : EntityController {

        private Entity _entity;

        /// <summary>The entity's status effect state, or null while it has no model.</summary>
        public StatusEffectState State {
            get {
                if (_entity == null) _entity = GetComponent<Entity>();
                var model = _entity != null ? _entity.Model : null;
                return model != null ? model.StatusEffects : null;
            }
        }

        public StatusEffectInstance Apply(StatusEffectDefinition definition, UniqueId applier = default, StatusEffectOverrides overrides = default) {
            var state = State;
            return state != null ? state.Apply(definition, applier, overrides) : null;
        }

        public void Remove(StatusEffectInstance instance) {
            var state = State;
            if (state != null) state.Remove(instance);
        }

        public int RemoveWhere(TagQuery query) {
            var state = State;
            return state != null ? state.RemoveWhere(query) : 0;
        }

        public bool Has(StatusEffectDefinition definition) {
            var state = State;
            return state != null && state.Has(definition);
        }

        public StatusEffectInstance Find(StatusEffectDefinition definition) {
            var state = State;
            return state != null ? state.Find(definition) : null;
        }

        /// <summary>The active effects, for a HUD. Empty while the entity has no model.</summary>
        public IReadOnlyList<StatusEffectInstance> Active {
            get {
                var state = State;
                return state != null ? state.Active : (IReadOnlyList<StatusEffectInstance>)System.Array.Empty<StatusEffectInstance>();
            }
        }
    }
}
