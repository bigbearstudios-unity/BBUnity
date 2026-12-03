using BBUnity.Entities;

namespace BBUnity.StatusEffects {

    /// <summary>
    /// What status effect durations and periodic intervals count on, and only that: game time in a real-time game, or a turn
    /// clock that a turn-based pack supplies. The state asks it how much of a tick's global delta passes for an entity.
    /// </summary>
    public interface IEffectClock {

        /// <summary>How many of this clock's units pass for <paramref name="entity"/> when the game advances by <paramref name="globalDelta"/> seconds.</summary>
        float DeltaFor(EntityModel entity, float globalDelta);
    }

    /// <summary>Game time scaled by the entity's own time scale, so pause, hit stop and slow motion are respected.</summary>
    public sealed class GameTimeEffectClock : IEffectClock {

        public static readonly GameTimeEffectClock Instance = new GameTimeEffectClock();

        public float DeltaFor(EntityModel entity, float globalDelta) {
            return entity != null ? globalDelta * entity.TimeScale : globalDelta;
        }
    }
}
