using BBUnity.GameFlow;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Input {

    /// <summary>
    /// A kind of screen or mode that decides what receives input: Gameplay, Menu, Dialogue, Pause. A source that belongs to a context
    /// (<see cref="PlayerIntentSource"/>) is live only while the context stack lets it through. A context that pauses does it through
    /// <c>PauseService</c>, the only owner of pause requests.
    /// </summary>
    [CreateAssetMenu(menuName = "BBUnity/Input/Input Context Definition", fileName = "InputContext")]
    public sealed class InputContextDefinition : NamedDefinition {

        [SerializeField, Tooltip("True: contexts below this one receive no input while it is open. False: a HUD overlay that lets input through.")]
        private bool _blocksBelow = true;
        [SerializeField, Tooltip("True: opening this context pauses the game (through PauseService) until it closes.")]
        private bool _pausesGame;
        [SerializeField, Tooltip("Why it pauses, when it does.")]
        private PauseReason _pauseReason = PauseReason.Menu;
        [SerializeField] private bool _pointerVisible;

        public bool BlocksBelow => _blocksBelow;
        public bool PausesGame => _pausesGame;
        public PauseReason PauseReason => _pauseReason;
        public bool PointerVisible => _pointerVisible;
    }
}
