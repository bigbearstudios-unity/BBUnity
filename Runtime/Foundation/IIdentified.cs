using BBUnity.Identity;

namespace BBUnity {
    /// <summary>
    /// Something with a <see cref="UniqueId"/> that a registry can look up: a scene component (<c>UniqueBehaviour</c>),
    /// a definition asset, or an entity model. The id must not change while the object is registered.
    /// </summary>
    public interface IIdentified {
        UniqueId Id { get; }
    }
}
