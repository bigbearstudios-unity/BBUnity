using System;
using UnityEngine;
using BBUnity.Composition;

namespace BBUnity.Entities.Building {

    /// <summary>
    /// A trait that gives an entity everything an <see cref="EntityCapabilityDefinition"/> builds (components, child objects,
    /// subclass slots). The capability asset stays a shareable asset, so it is the build-time half of an entity trait.
    /// </summary>
    [Serializable]
    public sealed class CapabilityTrait : EntityTrait {

        [SerializeField] private EntityCapabilityDefinition _capability;

        public CapabilityTrait() { }

        public CapabilityTrait(EntityCapabilityDefinition capability) {
            _capability = capability;
        }

        public EntityCapabilityDefinition Capability => _capability;
    }
}
