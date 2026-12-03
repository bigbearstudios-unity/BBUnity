using BBUnity.Events;
using BBUnity.Identity;

namespace BBUnity.Tags {

    /// <summary>A tag with the bus flag appeared on an entity (it went from no source to one). Not published for other tags.</summary>
    public readonly struct TagAdded : IGameEvent {

        public TagAdded(UniqueId entity, TagDefinition tag) {
            Entity = entity;
            Tag = tag;
        }

        public UniqueId Entity { get; }

        public TagDefinition Tag { get; }
    }

    /// <summary>A tag with the bus flag left an entity (its last source was removed). Not published for other tags.</summary>
    public readonly struct TagRemoved : IGameEvent {

        public TagRemoved(UniqueId entity, TagDefinition tag) {
            Entity = entity;
            Tag = tag;
        }

        public UniqueId Entity { get; }

        public TagDefinition Tag { get; }
    }
}
