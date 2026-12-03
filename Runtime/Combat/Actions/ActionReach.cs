using System;
using BBUnity.Composition;
using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>How far the action reaches, so the AI knows how close to get and <c>CanUse</c> can answer "in range".</summary>
    [TraitContract]
    public interface IHasReach {
        float Distance { get; }
    }

    /// <summary>The distance, in world units, within which the action can hit its target. An action without it has no range limit.</summary>
    [Serializable]
    public sealed class Reach : ActionTrait, IHasReach {

        [SerializeField, Min(0f), Tooltip("World units from the user to the target.")]
        private float _distance = 1.5f;

        public Reach() { }

        public Reach(float distance) { _distance = distance; }

        public float Distance => _distance;
    }
}
