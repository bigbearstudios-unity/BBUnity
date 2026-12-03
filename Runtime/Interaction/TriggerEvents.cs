using BBUnity.Events;
using UnityEngine;

namespace BBUnity.Interaction {

    /// <summary>Published on the game bus when an accepted object enters a trigger volume.</summary>
    public readonly struct TriggerEntered : IGameEvent {

        public TriggerEntered(ITriggerVolume volume, GameObject occupant) {
            Volume = volume;
            Occupant = occupant;
        }

        public ITriggerVolume Volume { get; }

        public GameObject Occupant { get; }
    }

    /// <summary>Published on the game bus when an accepted object leaves a trigger volume, or is still inside when the volume is disabled (an object destroyed inside is dropped without an exit).</summary>
    public readonly struct TriggerExited : IGameEvent {

        public TriggerExited(ITriggerVolume volume, GameObject occupant) {
            Volume = volume;
            Occupant = occupant;
        }

        public ITriggerVolume Volume { get; }

        public GameObject Occupant { get; }
    }
}
