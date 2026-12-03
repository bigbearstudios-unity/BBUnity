using BBUnity.Events;
using BBUnity.Identity;

namespace BBUnity.Combat {

    /// <summary>An entity used an action: its cost was spent and its cooldown started. Published on the game bus.</summary>
    public readonly struct ActionUsed : IGameEvent {

        public ActionUsed(UniqueId entity, UniqueId action) {
            Entity = entity;
            Action = action;
        }

        public UniqueId Entity { get; }

        /// <summary>The id of the <see cref="CombatActionDefinition"/>.</summary>
        public UniqueId Action { get; }
    }
}
