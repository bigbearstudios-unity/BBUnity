using UnityEngine;
using UnityEngine.InputSystem;

using System.Collections.Generic;
using BBUnity.Input.Actions;
using BBUnity.Input.Internal;
using BBUnity.Input.Mappings;


namespace BBUnity.Input {

    [AddComponentMenu("BBUnity/Input/Unity Player Input Controller")]
    [RequireComponent(typeof(PlayerInput))]
    public class UnityPlayerInputController : InputController {
        private static readonly BBUnity.Diagnostics.LogChannel Channel = new BBUnity.Diagnostics.LogChannel("Input");

        [SerializeField, Tooltip("The reference to the Unity Player Input Component")]
        private PlayerInput _playerInput = null;

        [SerializeReference, Tooltip("The individual mappings to our PlayerInput")]
        private List<UnityActionMapping> _actionMappings;

        [SerializeField, Tooltip("The compatibility shim: when set, this controller also writes its buttons and movement into the Intent (by the map's action names), so states can read intents while the old mappings stay in place. Built by the 6.3 migration.")]
        private IntentMapDefinition _intentMap;

        /// <summary>
        /// List of the actions, these are mapped to the key used to get the action
        /// </summary>
        private Dictionary<string, UnityInputAction> _actions;

        public void _Editor_AddMovementMapping() {
            _actionMappings.Add(new UnityMovementActionMapping());
        }

        public void _Editor_AddButtonMapping() {
            _actionMappings.Add(new UnityButtonActionMapping());
        }

        public void _Editor_AddAxisMapping() {
            _actionMappings.Add(new UnityAxisActionMapping());
        }

        private void Awake() {
            if(_playerInput ==  null) { throw new InvalidPlayerInputObjectException(); }

            _actions = BuildActionFromMappings(_actionMappings);
            if (_intentMap != null) { _intentMap.Configure(Current); }
        }

        /// <summary>The shim's map: which of this controller's mappings feed which intent.</summary>
        public IntentMapDefinition IntentMap {
            get { return _intentMap; }
            set { _intentMap = value; if (value != null) { value.Configure(Current); } }
        }

        public override BBUnity.Tags.TagDefinition TagNamed(string tagName) { return _intentMap != null ? _intentMap.TagNamed(tagName) : null; }

        protected override void OnEnable() {
            base.OnEnable();
            if (_intentMap != null && Game.HasSession) {
                var entity = EntityComponent;
                var model = entity != null ? entity.EnsureModel() : null;
                Game.Session.Players.Bind(0, this, model != null ? model.Id : default);
            }
        }

        protected override void OnDisable() {
            base.OnDisable();
            if (Game.HasSession) { Game.Session.Players.Unbind(0, this); }
        }

        private void Update() {
            float deltaTime = Time.deltaTime;

            foreach(UnityInputAction action in _actions.Values) {
                action.Update(deltaTime);
            }

            FeedIntent();
        }

        // The shim: the legacy mappings' frame-accurate presses become intent presses, latched at the next fixed tick.
        private void FeedIntent() {
            if (_intentMap == null) { return; }

            var bindings = _intentMap.Bindings;
            for (int i = 0; i < bindings.Count; i++) {
                IntentBinding binding = bindings[i];
                UnityInputAction action;
                if (binding == null || string.IsNullOrEmpty(binding.Action) || !_actions.TryGetValue(binding.Action, out action)) { continue; }

                switch (binding.Kind) {
                    case IntentBindingKind.Button:
                        UnityInputButtonAction button = action as UnityInputButtonAction;
                        if (button == null || binding.Tag == null) { break; }
                        if (button.Pressed) { Current.Press(binding.Tag); }
                        if (button.Released) { Current.Release(binding.Tag); }
                        break;
                    case IntentBindingKind.Move:
                        UnityInputAxisAction axis = action as UnityInputAxisAction;
                        if (axis != null) { Current.SetMove(new Vector2(axis.X, axis.Y)); }
                        break;
                }
            }
        }

        /// <summary>
        /// Creates a brand new instance of Dictionary<string, UnityInputAction> which will be filled
        /// with the mappings 
        /// </summary>
        private Dictionary<string, UnityInputAction> BuildActionFromMappings(List<UnityActionMapping> mappings) {
            Dictionary<string, UnityInputAction> actions = new Dictionary<string, UnityInputAction>();

            foreach(UnityActionMapping mapping in mappings) {
                // A [SerializeReference] entry whose type was renamed or removed deserializes as null.
                if (mapping == null) {
                    Game.Log.Warning(Channel, "{0}: an action mapping has a missing type (renamed or removed) and was skipped. Re-add it in the Inspector.", name);
                    continue;
                }

                actions.Add(
                    mapping.Action,
                    mapping.BuildAction(_playerInput)
                );
            }

            return actions;
        }

        public UnityInputAxisAction Movement {
            get { return (UnityInputAxisAction)GetAction("Movement"); }
        }

        public UnityInputAxisAction Axis(string key) {
            return (UnityInputAxisAction)GetAction(key);
        }

        public UnityInputButtonAction Button(string key) {
            return (UnityInputButtonAction)GetAction(key);
        }

        private UnityInputAction GetAction(string key) {
            if (!_actions.TryGetValue(key, out UnityInputAction action)) {
                throw new MissingActionMappingException(key, gameObject.name);
            }

            return action;
        }

        public bool HasMovementMapping {
            get {
                foreach(UnityActionMapping mapping in _actionMappings) {
                    if(mapping.IsMovementType) { return true; }
                }

                return false;
            }
        }

        private void Reset() {
            if(_actionMappings == null) { _actionMappings = new List<UnityActionMapping>(); }

            if(!HasMovementMapping) {
                _Editor_AddMovementMapping();
            }

            if(_playerInput == null) {
                _playerInput = GetComponent<PlayerInput>();
            }
        }
    }
}