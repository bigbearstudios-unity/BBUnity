namespace BBUnity.Events {
    /// <summary>
    /// Marks a struct as an event that can go through the <see cref="EventBus"/>. Name it in the past tense, subject
    /// then verb (<c>EntityDied</c>). An event that names an entity also carries that entity's <c>UniqueId</c>, so it
    /// can be logged or recorded without the object. The system that publishes an event declares it.
    /// </summary>
    public interface IGameEvent {
    }
}
