using System;
using System.Collections.Generic;
using BBUnity.Composition;
using UnityEngine;

namespace BBUnity.Social {

    /// <summary>
    /// The entity trait that puts an entity on one or more sides. It sits beside the team trait of Combat Delivery.md and is
    /// indexed by <see cref="Tags.EntityQueryService"/>. The factions an entity actually has can be changed at run time
    /// (a charmed enemy changes side) through its <see cref="FactionState"/>; this trait is the starting point.
    /// </summary>
    [Serializable]
    public sealed class Faction : EntityTrait {

        [SerializeField] private List<FactionDefinition> _factions = new List<FactionDefinition>();

        public Faction() { }

        public Faction(params FactionDefinition[] factions) {
            _factions = new List<FactionDefinition>(factions);
        }

        public IReadOnlyList<FactionDefinition> Factions => _factions;
    }
}
