using BBUnity.Events;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>An instant ray was fired. Published on the game bus; <see cref="End"/> is where it stopped (the range, a wall or the last thing it hit).</summary>
    public readonly struct HitscanFired : IGameEvent {

        public HitscanFired(UniqueId attacker, UniqueId action, Vector3 from, Vector3 end, int hits) {
            Attacker = attacker;
            Action = action;
            From = from;
            End = end;
            Hits = hits;
        }

        public UniqueId Attacker { get; }
        public UniqueId Action { get; }
        public Vector3 From { get; }
        public Vector3 End { get; }
        public int Hits { get; }
    }

    /// <summary>A beam switched on.</summary>
    public readonly struct BeamStarted : IGameEvent {

        public BeamStarted(UniqueId attacker, UniqueId action) {
            Attacker = attacker;
            Action = action;
        }

        public UniqueId Attacker { get; }
        public UniqueId Action { get; }
    }

    /// <summary>A beam switched off (its duration ran out, it was stopped, or its owner went).</summary>
    public readonly struct BeamEnded : IGameEvent {

        public BeamEnded(UniqueId attacker, UniqueId action) {
            Attacker = attacker;
            Action = action;
        }

        public UniqueId Attacker { get; }
        public UniqueId Action { get; }
    }

    /// <summary>An area resolved once (an explosion, one pulse of a zone). <see cref="Hits"/> counts the hits that landed.</summary>
    public readonly struct AreaTriggered : IGameEvent {

        public AreaTriggered(UniqueId attacker, UniqueId action, Vector3 centre, int hits) {
            Attacker = attacker;
            Action = action;
            Centre = centre;
            Hits = hits;
        }

        public UniqueId Attacker { get; }
        public UniqueId Action { get; }
        public Vector3 Centre { get; }
        public int Hits { get; }
    }
}
