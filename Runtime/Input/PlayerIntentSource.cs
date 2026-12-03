using System.Collections.Generic;
using BBUnity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BBUnity.Input {

    /// <summary>
    /// The player's <see cref="IntentSource"/>: each frame it reads the Unity <see cref="PlayerInput"/>'s actions through an
    /// <see cref="IntentMapDefinition"/> and writes presses, releases, move and aim into the intent, which latches at the next fixed tick. It belongs to
    /// an input context (null is Gameplay) and writes nothing while another blocking context is open; a context change lets go of everything held.
    /// It binds itself to a player slot, so <c>Game.Session.Players</c> knows which entity this player controls.
    /// </summary>
    [AddComponentMenu("BBUnity/Input/Player Intent Source")]
    [RequireComponent(typeof(PlayerInput))]
    public class PlayerIntentSource : IntentSource {

        [SerializeField] private PlayerInput _playerInput;
        [SerializeField, Tooltip("Which input action produces which intent.")] private IntentMapDefinition _map;
        [SerializeField, Tooltip("The context this player's input belongs to. Empty is the base Gameplay context.")] private InputContextDefinition _context;
        [SerializeField, Min(0), Tooltip("The local player slot: 0 for single player.")] private int _slot;

        private InputAction[] _actions;
        private int _seenVersion = -1;
        private bool _receiving = true;

        public IntentMapDefinition Map {
            get { return _map; }
            set { _map = value; Bind(); }
        }

        public override BBUnity.Tags.TagDefinition TagNamed(string tagName) { return _map != null ? _map.TagNamed(tagName) : null; }

        public int Slot => _slot;

        public InputContextDefinition Context => _context;

        private void Reset() {
            _playerInput = GetComponent<PlayerInput>();
        }

        protected override void OnEnable() {
            base.OnEnable();
            Bind();
            PublishSlot();
        }

        protected override void OnDisable() {
            base.OnDisable();
            if (Game.HasSession) Game.Session.Players.Unbind(_slot, this);
        }

        // Resolves the actions by name once. A name the asset does not have is reported, and that binding is skipped.
        private void Bind() {
            _actions = null;
            if (_map == null || _playerInput == null || _playerInput.actions == null) return;
            Configure(_map);
            var bindings = _map.Bindings;
            _actions = new InputAction[bindings.Count];
            for (var i = 0; i < bindings.Count; i++) {
                var binding = bindings[i];
                if (binding == null || string.IsNullOrEmpty(binding.Action)) continue;
                _actions[i] = _playerInput.actions.FindAction(binding.Action, false);
                if (_actions[i] == null) Game.Log.Warning(new BBUnity.Diagnostics.LogChannel("Input"), "{0}: the input action '{1}' is not in the Input Actions asset, so its binding is skipped.", name, binding.Action);
            }
        }

        private void PublishSlot() {
            if (!Game.HasSession) return;
            var entity = EntityComponent;
            var model = entity != null ? entity.EnsureModel() : null;
            Game.Session.Players.Bind(_slot, this, model != null ? model.Id : default);
        }

        private void Update() {
            if (_actions == null) return;

            var input = Game.HasRoot ? Game.Input : null;
            if (input != null && input.Version != _seenVersion) {
                _seenVersion = input.Version;
                // A context change: everything held is released, and a held button must be pressed again.
                Current.Clear();
            }

            var receiving = input == null || input.Receives(_context);
            if (!receiving) {
                if (_receiving) Current.Clear();
                _receiving = false;
                return;
            }
            _receiving = true;

            var bindings = _map.Bindings;
            for (var i = 0; i < _actions.Length; i++) {
                var action = _actions[i];
                if (action == null) continue;
                var binding = bindings[i];
                switch (binding.Kind) {
                    case IntentBindingKind.Button:
                        if (binding.Tag == null) break;
                        if (action.WasPressedThisFrame()) Current.Press(binding.Tag);
                        if (action.WasReleasedThisFrame()) Current.Release(binding.Tag);
                        break;
                    case IntentBindingKind.Move:
                        Current.SetMove(action.ReadValue<Vector2>());
                        break;
                    case IntentBindingKind.Aim:
                        Current.SetAim(action.ReadValue<Vector2>());
                        break;
                }
            }
        }

        private void Configure(IntentMapDefinition map) {
            map.Configure(Current);
        }
    }
}
