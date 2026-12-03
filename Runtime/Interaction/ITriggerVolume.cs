using System;
using System.Collections.Generic;
using BBUnity.Combat;
using UnityEngine;

namespace BBUnity.Interaction {

    /// <summary>
    /// The one contract for a region that notices what is inside it: area, hazard, kill, camera, combat-area and force
    /// volumes, and level transitions, all build on it. It has a shape, a filter that says which objects count, a mode and
    /// the objects inside now. An object counts once however many colliders it has, enters once and leaves once.
    /// </summary>
    public interface ITriggerVolume {

        SpatialShape Shape { get; }

        TriggerMode Mode { get; }

        /// <summary>Whether the filter lets this object count.</summary>
        bool Accepts(GameObject candidate);

        /// <summary>The accepted objects inside now. Objects that were destroyed while inside have already been dropped.</summary>
        IReadOnlyList<GameObject> Occupants { get; }

        bool IsOccupied { get; }

        /// <summary>For <see cref="TriggerMode.Occupied"/> and <see cref="TriggerMode.Count"/>: whether the condition holds now. Always false for the pulse modes.</summary>
        bool IsActive { get; }

        event Action<ITriggerVolume, GameObject> Entered;

        event Action<ITriggerVolume, GameObject> Exited;
    }
}
