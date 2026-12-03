using BBUnity.Events;

namespace BBUnity {

    /// <summary>Published on the game bus when a play session has been created and its services are ready.</summary>
    public readonly struct SessionStarted : IGameEvent {
        public SessionStarted(GameSession session) { Session = session; }
        public GameSession Session { get; }
    }

    /// <summary>Published on the game bus when a play session has ended and its services are gone.</summary>
    public readonly struct SessionEnded : IGameEvent {
    }
}
