using BBUnity.Events;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Movement {

    /// <summary>An entity was moved instantly (<see cref="MovementController.Warp"/>). A camera cuts unless <see cref="Cut"/> is false.</summary>
    public readonly struct EntityWarped : IGameEvent {
        public EntityWarped(UniqueId entity, Vector2 from, Vector2 to, bool cut) { Entity = entity; From = from; To = to; Cut = cut; }
        public UniqueId Entity { get; }
        public Vector2 From { get; }
        public Vector2 To { get; }
        public bool Cut { get; }
    }

    /// <summary>An entity left the ground by jumping.</summary>
    public readonly struct Jumped : IGameEvent {
        public Jumped(UniqueId entity) { Entity = entity; }
        public UniqueId Entity { get; }
    }

    /// <summary>An entity touched the ground again. <see cref="FallSpeed"/> is how fast it was falling.</summary>
    public readonly struct Landed : IGameEvent {
        public Landed(UniqueId entity, float fallSpeed) { Entity = entity; FallSpeed = fallSpeed; }
        public UniqueId Entity { get; }
        public float FallSpeed { get; }
    }

    /// <summary>A movement ability started.</summary>
    public readonly struct AbilityStarted : IGameEvent {
        public AbilityStarted(UniqueId entity, UniqueId ability) { Entity = entity; Ability = ability; }
        public UniqueId Entity { get; }
        public UniqueId Ability { get; }
    }

    /// <summary>A movement ability ended, on its own or because it was stopped.</summary>
    public readonly struct AbilityEnded : IGameEvent {
        public AbilityEnded(UniqueId entity, UniqueId ability) { Entity = entity; Ability = ability; }
        public UniqueId Entity { get; }
        public UniqueId Ability { get; }
    }

    /// <summary>How <see cref="MovementController.Warp"/> behaves. The default stops the body and cuts the camera.</summary>
    public struct WarpOptions {
        public bool KeepMomentum;
        public bool NoCameraCut;
    }
}
