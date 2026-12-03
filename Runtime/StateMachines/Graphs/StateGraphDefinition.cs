using System;
using System.Collections.Generic;
using BBUnity.Conditions;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.StateMachines.Graphs {

    /// <summary>How a transition waits for the animation.</summary>
    public enum TransitionWait {
        /// <summary>Fires as soon as its condition passes.</summary>
        Immediate,
        /// <summary>Fires only once the current animation has ended, as well as its condition passing.</summary>
        AfterAnimationEnd
    }

    /// <summary>One way out of a state: a condition and the state it goes to. The highest priority that passes wins; a tie goes to the one listed first.</summary>
    [Serializable]
    public sealed class StateTransition {

        [SerializeReference] private Condition _condition;
        [SerializeField, Tooltip("The state this goes to, by its id (so renaming a state does not break it).")] private UniqueId _target;
        [SerializeField, Tooltip("Higher is checked first.")] private int _priority;
        [SerializeField] private TransitionWait _wait = TransitionWait.Immediate;

        public StateTransition() { }

        public StateTransition(Condition condition, UniqueId target, int priority = 0, TransitionWait wait = TransitionWait.Immediate) {
            _condition = condition;
            _target = target;
            _priority = priority;
            _wait = wait;
        }

        /// <summary>What must hold. Empty always passes (a transition that fires once its wait rule is met).</summary>
        public Condition Condition => _condition;
        public UniqueId Target => _target;
        public int Priority => _priority;
        public TransitionWait Wait => _wait;
    }

    /// <summary>A transition checked from every state ("stagger interrupts everything"), except the states it excludes.</summary>
    [Serializable]
    public sealed class AnyStateTransition {

        [SerializeField] private StateTransition _transition = new StateTransition();
        [SerializeField, Tooltip("States it is not checked from: Dead from anywhere, Stagger from anywhere except Dead.")] private List<UniqueId> _except = new List<UniqueId>();

        public AnyStateTransition() { }

        public AnyStateTransition(StateTransition transition, params UniqueId[] except) {
            _transition = transition;
            _except.AddRange(except);
        }

        public StateTransition Transition => _transition;
        public IReadOnlyList<UniqueId> Except => _except;
    }

    /// <summary>One state of a graph: what it does on entering, each tick and leaving, and where it can go.</summary>
    [Serializable]
    public sealed class StateNode {

        [SerializeField] private UniqueId _id;
        [SerializeField, Tooltip("The state's name. It is also its key in the machine, so code can SetState by it.")] private string _name;
        [SerializeField, TextArea] private string _notes;
        [SerializeReference] private List<StateAction> _onEnter = new List<StateAction>();
        [SerializeReference] private List<StateAction> _onUpdate = new List<StateAction>();
        [SerializeReference] private List<StateAction> _onExit = new List<StateAction>();
        [SerializeField] private List<StateTransition> _transitions = new List<StateTransition>();

        public StateNode() { _id = UniqueId.New(); }

        public StateNode(string name) : this() { _name = name; }

        public UniqueId Id => _id;
        public string Name => _name;
        public string Notes => _notes;
        /// <summary>Run in order on entering. A <c>Wait</c> holds the rest of the list.</summary>
        public IList<StateAction> OnEnter => _onEnter;
        /// <summary>Ticked every tick while the state is current.</summary>
        public IList<StateAction> OnUpdate => _onUpdate;
        public IList<StateAction> OnExit => _onExit;
        public IList<StateTransition> Transitions => _transitions;

        public void Rename(string name) { _name = name; }
    }

    public enum GraphParameterKind { Bool, Int, Float }

    /// <summary>A typed value scoped to one machine (a CanChain flag, a ComboStep count): declared here, read by conditions and written by actions.</summary>
    [Serializable]
    public sealed class GraphParameter {

        [SerializeField] private string _name;
        [SerializeField] private GraphParameterKind _kind = GraphParameterKind.Float;
        [SerializeField] private float _default;

        public GraphParameter() { }

        public GraphParameter(string name, GraphParameterKind kind = GraphParameterKind.Float, float defaultValue = 0f) {
            _name = name;
            _kind = kind;
            _default = defaultValue;
        }

        public string Name => _name;
        public GraphParameterKind Kind => _kind;
        public float Default => _default;
    }

    /// <summary>
    /// An authored state machine (Todos 6.8): states with action lists and transitions, transitions checked from any state, an entry state and
    /// parameters. The asset is never changed at run time; each entity builds its own <see cref="GraphState"/>s from it. It can share one
    /// <c>StateController</c> with code states.
    /// </summary>
    [CreateAssetMenu(menuName = "BBUnity/StateMachines/State Graph Definition", fileName = "StateGraph")]
    public sealed class StateGraphDefinition : NamedDefinition {

        [SerializeField] private List<StateNode> _states = new List<StateNode>();
        [SerializeField] private List<AnyStateTransition> _anyState = new List<AnyStateTransition>();
        [SerializeField] private UniqueId _entry;
        [SerializeField] private List<GraphParameter> _parameters = new List<GraphParameter>();
        [SerializeField, Min(1), Tooltip("Most transitions one tick may take in a row. A loop of conditions that are all true stops here and is logged.")] private int _maxTransitionsPerTick = 8;

        public IReadOnlyList<StateNode> States => _states;
        public IReadOnlyList<AnyStateTransition> AnyState => _anyState;
        public IReadOnlyList<GraphParameter> Parameters => _parameters;
        public UniqueId Entry => _entry;
        public int MaxTransitionsPerTick => _maxTransitionsPerTick;

        /// <summary>Adds a state. The first one added is the entry unless <see cref="SetEntry"/> says otherwise.</summary>
        public StateNode AddState(string name) {
            var node = new StateNode(name);
            _states.Add(node);
            if (!_entry.IsValid) _entry = node.Id;
            return node;
        }

        public void SetEntry(StateNode node) {
            if (node == null) throw new ArgumentNullException(nameof(node));
            _entry = node.Id;
        }

        public void AddAnyState(AnyStateTransition transition) {
            if (transition == null) throw new ArgumentNullException(nameof(transition));
            _anyState.Add(transition);
        }

        public void AddParameter(GraphParameter parameter) {
            if (parameter == null) throw new ArgumentNullException(nameof(parameter));
            _parameters.Add(parameter);
        }

        public void SetMaxTransitionsPerTick(int count) { _maxTransitionsPerTick = Mathf.Max(1, count); }

        public StateNode Find(UniqueId id) {
            for (var i = 0; i < _states.Count; i++) {
                if (_states[i].Id.Equals(id)) return _states[i];
            }
            return null;
        }

        public StateNode Find(string name) {
            for (var i = 0; i < _states.Count; i++) {
                if (_states[i].Name == name) return _states[i];
            }
            return null;
        }

        /// <summary>Problems with the graph, one line each: no states, no entry, duplicate or empty names, a target that is not a state, a missing action.</summary>
        public void Validate(List<string> problems) {
            if (problems == null) throw new ArgumentNullException(nameof(problems));
            if (_states.Count == 0) { problems.Add("The graph has no states."); return; }
            if (Find(_entry) == null) problems.Add("The entry state is not one of the graph's states.");

            var names = new HashSet<string>();
            var ids = new HashSet<UniqueId>();
            for (var i = 0; i < _states.Count; i++) {
                var node = _states[i];
                if (string.IsNullOrEmpty(node.Name)) problems.Add("State " + i + " has no name.");
                else if (!names.Add(node.Name)) problems.Add("There are two states named " + node.Name + ".");
                if (!ids.Add(node.Id)) problems.Add("State " + node.Name + " shares its id with another state.");
                ValidateActions(node.OnEnter, node.Name + " on enter", problems);
                ValidateActions(node.OnUpdate, node.Name + " on update", problems);
                ValidateActions(node.OnExit, node.Name + " on exit", problems);
                for (var t = 0; t < node.Transitions.Count; t++) ValidateTransition(node.Transitions[t], node.Name, problems);
            }
            for (var i = 0; i < _anyState.Count; i++) {
                var any = _anyState[i];
                if (any == null || any.Transition == null) { problems.Add("Any-state transition " + i + " is empty."); continue; }
                ValidateTransition(any.Transition, "any state", problems);
                for (var e = 0; e < any.Except.Count; e++) {
                    if (Find(any.Except[e]) == null) problems.Add("Any-state transition " + i + " excludes a state that is not in the graph.");
                }
            }
            var parameterNames = new HashSet<string>();
            for (var i = 0; i < _parameters.Count; i++) {
                if (string.IsNullOrEmpty(_parameters[i].Name) || !parameterNames.Add(_parameters[i].Name)) problems.Add("Parameter " + i + " has no name or repeats one.");
            }
        }

        private void ValidateTransition(StateTransition transition, string from, List<string> problems) {
            if (transition == null) { problems.Add("A transition from " + from + " is empty."); return; }
            if (Find(transition.Target) == null) problems.Add("A transition from " + from + " goes to a state that is not in the graph.");
        }

        private static void ValidateActions(IList<StateAction> actions, string where, List<string> problems) {
            for (var i = 0; i < actions.Count; i++) {
                if (actions[i] == null) problems.Add(where + ": action " + i + " is missing (its type was removed).");
            }
        }

        /// <summary>The graph as an indented outline, one line per state, action and transition. The editor's outline view shows this.</summary>
        public string Outline() {
            var text = new System.Text.StringBuilder();
            for (var i = 0; i < _states.Count; i++) {
                var node = _states[i];
                text.Append(node.Id.Equals(_entry) ? "> " : "  ").Append(node.Name).Append('\n');
                AppendActions(text, "on enter", node.OnEnter);
                AppendActions(text, "on update", node.OnUpdate);
                AppendActions(text, "on exit", node.OnExit);
                for (var t = 0; t < node.Transitions.Count; t++) AppendTransition(text, node.Transitions[t]);
            }
            for (var i = 0; i < _anyState.Count; i++) {
                if (_anyState[i] != null && _anyState[i].Transition != null) {
                    text.Append("  any state\n");
                    AppendTransition(text, _anyState[i].Transition);
                }
            }
            return text.ToString();
        }

        private static void AppendActions(System.Text.StringBuilder text, string label, IList<StateAction> actions) {
            for (var i = 0; i < actions.Count; i++) text.Append("      ").Append(label).Append(": ").Append(actions[i] != null ? actions[i].GetType().Name : "(missing)").Append('\n');
        }

        private void AppendTransition(System.Text.StringBuilder text, StateTransition transition) {
            var target = Find(transition.Target);
            text.Append("      if ").Append(transition.Condition != null ? transition.Condition.GetType().Name : "always")
                .Append(" -> ").Append(target != null ? target.Name : "(missing)")
                .Append(" [").Append(transition.Priority).Append(transition.Wait == TransitionWait.AfterAnimationEnd ? ", after animation" : string.Empty).Append("]\n");
        }
    }
}
