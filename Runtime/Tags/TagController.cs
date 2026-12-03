using System;
using System.Collections.Generic;
using BBUnity.Entities;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Tags {

    /// <summary>
    /// The thin host of an entity's <see cref="TagState"/> on a GameObject: it gives scripts, the inspector and the
    /// view's own reactions one place to ask about tags. It holds no rules; they live in the model's tag state, which
    /// works with no scene at all. With no model attached (an entity not built yet) it has no tags and ignores changes.
    /// </summary>
    [AddComponentMenu("BBUnity/Tags/Tag Controller")]
    public class TagController : EntityController {

        private Entity _entity;

        /// <summary>The entity's tag state, or null while it has no model.</summary>
        public TagState State {
            get {
                if (_entity == null) _entity = GetComponent<Entity>();
                var model = _entity != null ? _entity.Model : null;
                return model != null ? model.Tags : null;
            }
        }

        public bool Has(TagDefinition tag) {
            var state = State;
            return state != null && state.Has(tag);
        }

        public bool Matches(TagQuery query) {
            var state = State;
            return state != null ? state.Matches(query) : query.All.IsEmpty && query.Any.IsEmpty;
        }

        public bool Add(TagDefinition tag, UniqueId source) {
            var state = State;
            return state != null && state.Add(tag, source);
        }

        public bool Remove(TagDefinition tag, UniqueId source) {
            var state = State;
            return state != null && state.Remove(tag, source);
        }

        public void RemoveAll(UniqueId source) {
            var state = State;
            if (state != null) state.RemoveAll(source);
        }

        /// <summary>Copies the tags that are present into the list, for an inspector or a debugger.</summary>
        public void CopyPresentTo(List<TagDefinition> result) {
            if (result == null) throw new ArgumentNullException(nameof(result));
            var state = State;
            if (state != null) state.CopyPresentTo(result);
        }
    }
}
