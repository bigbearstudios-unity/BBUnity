using System;
using System.Collections.Generic;
using BBUnity.Identity;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Input {

    /// <summary>What an <see cref="IntentBinding"/> reads from its input action and writes into the intent.</summary>
    public enum IntentBindingKind {
        /// <summary>A button: a press and a release of the binding's intent tag.</summary>
        Button,
        /// <summary>A Vector2 action that sets the intent's move.</summary>
        Move,
        /// <summary>A Vector2 action that sets the intent's aim.</summary>
        Aim
    }

    /// <summary>One line of an <see cref="IntentMapDefinition"/>: the input action (by name in the Input Actions asset) and what it produces.</summary>
    [Serializable]
    public sealed class IntentBinding {

        [SerializeField, Tooltip("The input action's name in the Input Actions asset, such as Jump or Movement.")]
        private string _action;
        [SerializeField, Tooltip("What the action produces: a button press of the intent tag, the move or the aim.")]
        private IntentBindingKind _kind = IntentBindingKind.Button;
        [SerializeField, Tooltip("The intent tag a button produces. Unused for Move and Aim.")]
        private TagDefinition _tag;
        [SerializeField, Min(0f), Tooltip("Seconds a press stays available to be consumed after its tick (game time). 0 is the tick it was pressed in only.")]
        private float _bufferSeconds;

        public IntentBinding() { }

        public IntentBinding(string action, IntentBindingKind kind, TagDefinition tag = null, float bufferSeconds = 0f) {
            _action = action;
            _kind = kind;
            _tag = tag;
            _bufferSeconds = bufferSeconds;
        }

        public string Action => _action;
        public IntentBindingKind Kind => _kind;
        public TagDefinition Tag => _tag;
        public float BufferSeconds => _bufferSeconds;
    }

    /// <summary>
    /// Which input action produces which intent: the list of bindings a player's <see cref="PlayerIntentSource"/> reads. The physical keys and
    /// buttons stay in the Input Actions asset; this is the layer between, so code asks for an intent tag and never for a key or an action name.
    /// A game ships its own map.
    /// </summary>
    [CreateAssetMenu(menuName = "BBUnity/Input/Intent Map Definition", fileName = "IntentMap")]
    public sealed class IntentMapDefinition : NamedDefinition {

        [SerializeField] private List<IntentBinding> _bindings = new List<IntentBinding>();

        public IReadOnlyList<IntentBinding> Bindings => _bindings;

        public void Add(IntentBinding binding) {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            _bindings.Add(binding);
        }

        /// <summary>The button binding's intent tag with this name (the asset's file name), or null. Game code that names tags in strings goes through here.</summary>
        public TagDefinition TagNamed(string tagName) {
            for (var i = 0; i < _bindings.Count; i++) {
                var tag = _bindings[i] != null ? _bindings[i].Tag : null;
                if (tag != null && tag.name == tagName) return tag;
            }
            return null;
        }

        /// <summary>Sets each button's buffer window on the intent. Call once when the source starts.</summary>
        public void Configure(Intent intent) {
            if (intent == null) throw new ArgumentNullException(nameof(intent));
            for (var i = 0; i < _bindings.Count; i++) {
                var binding = _bindings[i];
                if (binding != null && binding.Kind == IntentBindingKind.Button && binding.Tag != null) intent.SetBuffer(binding.Tag, binding.BufferSeconds);
            }
        }

        /// <summary>Problems with the map, one line each: a binding with no action, a button with no tag, one tag on two bindings, a second move or aim.</summary>
        public void Validate(List<string> problems) {
            if (problems == null) throw new ArgumentNullException(nameof(problems));
            var tags = new HashSet<TagDefinition>();
            var moves = 0;
            var aims = 0;
            for (var i = 0; i < _bindings.Count; i++) {
                var binding = _bindings[i];
                if (binding == null) { problems.Add("Binding " + i + " is missing (its type was removed)."); continue; }
                if (string.IsNullOrEmpty(binding.Action)) problems.Add("Binding " + i + " names no input action.");
                if (binding.Kind == IntentBindingKind.Move) moves++;
                if (binding.Kind == IntentBindingKind.Aim) aims++;
                if (binding.Kind != IntentBindingKind.Button) continue;
                if (binding.Tag == null) problems.Add("Binding " + i + " (" + binding.Action + ") is a button with no intent tag.");
                else if (!tags.Add(binding.Tag)) problems.Add("The intent tag " + binding.Tag.name + " is on more than one binding.");
            }
            if (moves > 1) problems.Add("There is more than one Move binding.");
            if (aims > 1) problems.Add("There is more than one Aim binding.");
        }
    }
}
