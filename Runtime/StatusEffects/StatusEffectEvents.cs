using BBUnity.Events;
using BBUnity.Identity;

namespace BBUnity.StatusEffects {

    /// <summary>A status effect landed on an entity (a new application; not a refresh or a stack).</summary>
    public readonly struct StatusEffectApplied : IGameEvent {

        public StatusEffectApplied(UniqueId entity, StatusEffectDefinition definition, UniqueId applier) {
            Entity = entity;
            Definition = definition;
            Applier = applier;
        }

        public UniqueId Entity { get; }
        public StatusEffectDefinition Definition { get; }
        public UniqueId Applier { get; }
    }

    /// <summary>A status effect ended on an entity, for any reason (time, charges, a dispel, a replace, death).</summary>
    public readonly struct StatusEffectRemoved : IGameEvent {

        public StatusEffectRemoved(UniqueId entity, StatusEffectDefinition definition, UniqueId applier) {
            Entity = entity;
            Definition = definition;
            Applier = applier;
        }

        public UniqueId Entity { get; }
        public StatusEffectDefinition Definition { get; }
        public UniqueId Applier { get; }
    }

    /// <summary>A resistance stopped an effect from landing ("Resisted!" feedback).</summary>
    public readonly struct StatusEffectResisted : IGameEvent {

        public StatusEffectResisted(UniqueId entity, StatusEffectDefinition definition, UniqueId applier) {
            Entity = entity;
            Definition = definition;
            Applier = applier;
        }

        public UniqueId Entity { get; }
        public StatusEffectDefinition Definition { get; }
        public UniqueId Applier { get; }
    }
}
