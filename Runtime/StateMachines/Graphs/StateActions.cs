using System;
using BBUnity.Conditions;
using BBUnity.Identity;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.StateMachines.Graphs {

    /// <summary>Plays an animation state on the entity's animator.</summary>
    [Serializable]
    public sealed class PlayAnimation : StateAction {

        [SerializeField, Tooltip("The animator state's name.")] private string _state;
        [SerializeField, Tooltip("-1 is the animator's default layer.")] private int _layer = -1;
        [SerializeField, Range(0f, 1f)] private float _normalizedTime;

        public PlayAnimation() { }

        public PlayAnimation(string state, int layer = -1, float normalizedTime = 0f) {
            _state = state;
            _layer = layer;
            _normalizedTime = normalizedTime;
        }

        public string State => _state;

        public override bool Begin(StateActionContext context) {
            if (!string.IsNullOrEmpty(_state)) context.Host.PlayAnimation(_state, _layer, _normalizedTime);
            return true;
        }
    }

    /// <summary>Adds a tag to the entity for as long as the state lasts: it is held with the state as its source, so leaving the state removes it, even by an interrupt.</summary>
    [Serializable]
    public sealed class AddTag : StateAction {

        [SerializeField] private TagDefinition _tag;

        public AddTag() { }

        public AddTag(TagDefinition tag) { _tag = tag; }

        public TagDefinition Tag => _tag;

        public override bool Begin(StateActionContext context) {
            var model = context.Model;
            if (model != null && _tag != null) model.Tags.Add(_tag, context.Source);
            return true;
        }
    }

    /// <summary>Takes back a tag this state added, before the state ends.</summary>
    [Serializable]
    public sealed class RemoveTag : StateAction {

        [SerializeField] private TagDefinition _tag;

        public RemoveTag() { }

        public RemoveTag(TagDefinition tag) { _tag = tag; }

        public override bool Begin(StateActionContext context) {
            var model = context.Model;
            if (model != null && _tag != null) model.Tags.Remove(_tag, context.Source);
            return true;
        }
    }

    /// <summary>Sets a graph parameter (a bool as 0 or 1).</summary>
    [Serializable]
    public sealed class SetParameter : StateAction {

        [SerializeField] private string _name;
        [SerializeField] private float _value;
        [SerializeField, Tooltip("Add the value to the parameter instead of setting it (a combo step going up by one).")] private bool _add;

        public SetParameter() { }

        public SetParameter(string name, float value, bool add = false) {
            _name = name;
            _value = value;
            _add = add;
        }

        public override bool Begin(StateActionContext context) {
            var parameters = context.Runtime.Parameters;
            parameters.Set(_name, _add ? parameters.Get(_name) + _value : _value);
            return true;
        }
    }

    /// <summary>Waits, in the entity's game time (hit stop holds it), before the actions after it run.</summary>
    [Serializable]
    public sealed class Wait : StateAction {

        [SerializeField, Min(0f)] private float _seconds = 0.5f;

        public Wait() { }

        public Wait(float seconds) { _seconds = seconds; }

        public float Seconds => _seconds;

        public override bool Begin(StateActionContext context) { return _seconds <= 0f; }

        public override bool Tick(StateActionContext context, float delta) { return context.Elapsed >= _seconds; }
    }

    /// <summary>Runs shared outcomes with the entity as the actor, so every outcome in the library is usable in a state without a new action.</summary>
    [Serializable]
    public sealed class RunOutcome : StateAction {

        [SerializeReference] private System.Collections.Generic.List<Outcome> _outcomes = new System.Collections.Generic.List<Outcome>();

        public RunOutcome() { }

        public RunOutcome(params Outcome[] outcomes) { _outcomes.AddRange(outcomes); }

        public override bool Begin(StateActionContext context) {
            var model = context.Model;
            if (model == null) return true;
            var outcomeContext = new OutcomeContext { Self = model, Source = context.Source, Lifetime = model.Lifetime, Events = Game.HasRoot ? Game.Events : null };
            for (var i = 0; i < _outcomes.Count; i++) {
                if (_outcomes[i] != null) _outcomes[i].Execute(outcomeContext);
            }
            return true;
        }
    }
}
