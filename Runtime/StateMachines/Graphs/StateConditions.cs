using System;
using BBUnity.Conditions;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.StateMachines.Graphs {

    /// <summary>True once the state has lasted this long, in the entity's game time.</summary>
    [Serializable]
    public sealed class TimeInState : Condition {

        // Tick lengths add up slightly short (five of 0.02 are just under 0.1), which would cost one extra tick.
        private const float Tolerance = 0.0001f;

        [SerializeField, Min(0f)] private float _seconds = 0.5f;

        public TimeInState() { }

        public TimeInState(float seconds) { _seconds = seconds; }

        public override ConditionResult Evaluate(ConditionContext context) {
            var state = (context as StateConditionContext)?.State;
            return state != null && state.TimeInState >= _seconds - Tolerance ? ConditionResult.Pass : ConditionResult.Fail();
        }
    }

    /// <summary>True once the current animation has played to its end.</summary>
    [Serializable]
    public sealed class AnimationEnded : Condition {

        public override ConditionResult Evaluate(ConditionContext context) {
            var state = (context as StateConditionContext)?.State;
            return state != null && state.Runtime.Host.GetEventFlag(GraphState.Flags.AnimationEnded) ? ConditionResult.Pass : ConditionResult.Fail();
        }
    }

    /// <summary>True while an animation event flag is raised (AnimationAllowCancellation, AnimationAllowMovement).</summary>
    [Serializable]
    public sealed class AnimationEventRaised : Condition {

        [SerializeField] private string _name;

        public AnimationEventRaised() { }

        public AnimationEventRaised(string name) { _name = name; }

        public override ConditionResult Evaluate(ConditionContext context) {
            var state = (context as StateConditionContext)?.State;
            return state != null && state.Runtime.Host.GetEventFlag(_name) ? ConditionResult.Pass : ConditionResult.Fail();
        }
    }

    /// <summary>
    /// True when the entity's intent has a press of the tag. It uses the press up when <c>Consume</c> is set (the default), so one buffered press
    /// cannot trigger two transitions; without it, it only reads that the tag was pressed in this tick.
    /// </summary>
    [Serializable]
    public sealed class IntentPressed : Condition {

        [SerializeField] private TagDefinition _tag;
        [SerializeField] private bool _consume = true;

        public IntentPressed() { }

        public IntentPressed(TagDefinition tag, bool consume = true) {
            _tag = tag;
            _consume = consume;
        }

        public override ConditionResult Evaluate(ConditionContext context) {
            var state = (context as StateConditionContext)?.State;
            var intent = state != null ? state.Runtime.Host.Intent : null;
            if (intent == null || _tag == null) return ConditionResult.Fail();
            var pressed = _consume ? intent.TryConsume(_tag) : intent.Pressed(_tag);
            return pressed ? ConditionResult.Pass : ConditionResult.Fail();
        }
    }

    /// <summary>True while the entity's intent holds the tag.</summary>
    [Serializable]
    public sealed class IntentHeld : Condition {

        [SerializeField] private TagDefinition _tag;

        public IntentHeld() { }

        public IntentHeld(TagDefinition tag) { _tag = tag; }

        public override ConditionResult Evaluate(ConditionContext context) {
            var state = (context as StateConditionContext)?.State;
            var intent = state != null ? state.Runtime.Host.Intent : null;
            return intent != null && _tag != null && intent.Held(_tag) ? ConditionResult.Pass : ConditionResult.Fail();
        }
    }

    public enum ParameterComparison { Equals, NotEquals, Greater, GreaterOrEqual, Less, LessOrEqual }

    /// <summary>Compares a graph parameter with a value (a bool parameter is 0 or 1).</summary>
    [Serializable]
    public sealed class ParameterCompare : Condition {

        [SerializeField] private string _name;
        [SerializeField] private ParameterComparison _comparison = ParameterComparison.Equals;
        [SerializeField] private float _value = 1f;

        public ParameterCompare() { }

        public ParameterCompare(string name, ParameterComparison comparison, float value) {
            _name = name;
            _comparison = comparison;
            _value = value;
        }

        public override ConditionResult Evaluate(ConditionContext context) {
            var state = (context as StateConditionContext)?.State;
            if (state == null) return ConditionResult.Fail();
            var actual = state.Runtime.Parameters.Get(_name);
            bool passed;
            switch (_comparison) {
                case ParameterComparison.Equals: passed = Mathf.Approximately(actual, _value); break;
                case ParameterComparison.NotEquals: passed = !Mathf.Approximately(actual, _value); break;
                case ParameterComparison.Greater: passed = actual > _value; break;
                case ParameterComparison.GreaterOrEqual: passed = actual >= _value; break;
                case ParameterComparison.Less: passed = actual < _value; break;
                default: passed = actual <= _value; break;
            }
            return passed ? ConditionResult.Pass : ConditionResult.Fail();
        }
    }
}
