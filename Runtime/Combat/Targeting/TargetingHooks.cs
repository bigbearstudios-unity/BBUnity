using BBUnity.Entities;
using UnityEngine;

namespace BBUnity.Combat.Targeting {

    /// <summary>
    /// Where the entity wants to aim, from the player's input or an AI. Put it on the entity (any component implementing it). With none, the entity
    /// aims the way it faces. Input arrives with the aim resolvers (Phase 6).
    /// </summary>
    public interface IAimSource {
        /// <summary>The aim direction (need not be unit length), or false for no opinion (the facing is used).</summary>
        bool TryGetAim(out Vector2 aim);
    }

    /// <summary>Whether a seeker can perceive a candidate (a hidden enemy cannot be locked). With none on the entity, everything counts as visible. Perception arrives in Phase 6.</summary>
    public interface ICandidateVisibility {
        bool CanSee(EntityModel seeker, EntityModel candidate);
    }

    /// <summary>How much an entity wants to hurt each candidate (an AI's threat table). <c>HighestThreat</c> reads it, and falls back to the nearest without one.</summary>
    public interface IThreatSource {
        float ThreatOf(EntityModel target);
    }
}
