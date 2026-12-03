using System;
using System.Collections.Generic;
using BBUnity.Conditions;
using BBUnity.Diagnostics;
using BBUnity.Entities;
using BBUnity.Identity;
using BBUnity.Input;
using UnityEngine;

namespace BBUnity.StateMachines.Graphs {

    /// <summary>What a graph needs from the thing that runs it (a <c>StateController</c>, or a fake in a test): the entity, its intent, time, and the animation.</summary>
    public interface IStateGraphHost {

        /// <summary>The entity the graph drives, or null for one with no model (conditions on tags then fail).</summary>
        EntityModel Model { get; }

        /// <summary>The entity's intent, or null when it has no intent source.</summary>
        Intent Intent { get; }

        /// <summary>Game seconds since the last tick of the machine, scaled by the entity's own time.</summary>
        float DeltaTime { get; }

        bool GetEventFlag(string name);

        void SetEventFlag(string name, bool value);

        void PlayAnimation(string state, int layer, float normalizedTime);
    }

    /// <summary>
    /// The values of a graph's parameters for one entity, by name (a bool is 0 or 1). Set from the graph's declared defaults, read by conditions and
    /// written by actions. Plain data, no allocation after construction.
    /// </summary>
    public sealed class GraphParameters {

        private readonly string[] _names;
        private readonly float[] _values;

        public GraphParameters(IReadOnlyList<GraphParameter> declared) {
            _names = new string[declared.Count];
            _values = new float[declared.Count];
            for (var i = 0; i < declared.Count; i++) {
                _names[i] = declared[i].Name;
                _values[i] = declared[i].Default;
            }
        }

        public int Count => _names.Length;

        public bool Has(string name) { return IndexOf(name) >= 0; }

        public float Get(string name) {
            var index = IndexOf(name);
            return index >= 0 ? _values[index] : 0f;
        }

        public bool GetBool(string name) { return Get(name) != 0f; }

        /// <summary>Sets a declared parameter. An undeclared name is ignored and false is returned.</summary>
        public bool Set(string name, float value) {
            var index = IndexOf(name);
            if (index < 0) return false;
            _values[index] = value;
            return true;
        }

        private int IndexOf(string name) {
            for (var i = 0; i < _names.Length; i++) {
                if (_names[i] == name) return i;
            }
            return -1;
        }
    }

    /// <summary>The condition context a graph's transitions are tested with: the shared fields (Self) plus the state asking, for the conditions that read time in state, animation flags, intents and parameters.</summary>
    public sealed class StateConditionContext : ConditionContext {
        public GraphState State { get; set; }
    }

    /// <summary>What a <see cref="StateAction"/> sees: the state and the graph around it, and a scratch timer for the action in progress.</summary>
    public sealed class StateActionContext {
        public GraphState State { get; internal set; }
        public StateGraphRuntime Runtime { get; internal set; }
        public IStateGraphHost Host => Runtime.Host;
        public EntityModel Model => Runtime.Host.Model;
        /// <summary>The state's id, used as the source of tags and effects it grants, so leaving removes them all at once.</summary>
        public UniqueId Source => State.Node.Id;
        /// <summary>Seconds the current action has been running (a <c>Wait</c> counts it).</summary>
        public float Elapsed { get; internal set; }
    }

    /// <summary>
    /// One small step of a state: instant (runs and is done), timed (a <c>Wait</c>) or continuous (ticked while the state lasts). A list runs in order;
    /// an action that is not done holds the actions after it. Actions are stateless data: anything an action must remember goes in the
    /// context's <see cref="StateActionContext.Elapsed"/> or the graph's parameters, because one definition serves every entity.
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class StateAction {

        /// <summary>Runs the action. True when it is finished; false to be ticked until it is.</summary>
        public abstract bool Begin(StateActionContext context);

        /// <summary>Called each tick while the action has not finished. True when it is.</summary>
        public virtual bool Tick(StateActionContext context, float delta) { return true; }

        /// <summary>Called when the state is left, for an action that has not finished or that holds something.</summary>
        public virtual void End(StateActionContext context) { }
    }

    /// <summary>
    /// One entity's running copy of a graph: the parameters, the states built from the definition, and the host. <see cref="Build"/> adds the
    /// states to a machine under their names. Plain logic; <c>StateController.AddGraph</c> is the scene-side caller.
    /// </summary>
    public sealed class StateGraphRuntime {

        private static readonly LogChannel Channel = new LogChannel("StateGraph");

        private readonly List<GraphState> _states = new List<GraphState>();
        private readonly Dictionary<UniqueId, GraphState> _byId = new Dictionary<UniqueId, GraphState>();
        private readonly StateConditionContext _conditions = new StateConditionContext();
        private readonly StateActionContext _actions = new StateActionContext();

        public StateGraphRuntime(StateGraphDefinition definition, IStateGraphHost host) {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Host = host ?? throw new ArgumentNullException(nameof(host));
            Parameters = new GraphParameters(definition.Parameters);
        }

        public StateGraphDefinition Definition { get; }

        public IStateGraphHost Host { get; }

        public GraphParameters Parameters { get; }

        public IReadOnlyList<GraphState> States => _states;

        internal StateConditionContext Conditions => _conditions;

        internal StateActionContext Actions => _actions;

        /// <summary>The state the graph starts in, or null when it has none.</summary>
        public GraphState Entry {
            get {
                GraphState entry;
                return _byId.TryGetValue(Definition.Entry, out entry) ? entry : null;
            }
        }

        public GraphState StateFor(UniqueId id) {
            GraphState state;
            return _byId.TryGetValue(id, out state) ? state : null;
        }

        /// <summary>Makes a <see cref="GraphState"/> for each node and adds it to the machine under the node's name.</summary>
        public void Build(StateMachine machine) {
            if (machine == null) throw new ArgumentNullException(nameof(machine));
            if (_states.Count > 0) throw new InvalidOperationException("The graph has already been built.");

            var problems = new List<string>();
            Definition.Validate(problems);
            if (problems.Count > 0 && Game.HasRoot) Game.Log.Error(Channel, "{0}: {1}", Definition.name, string.Join(" ", problems));

            var nodes = Definition.States;
            for (var i = 0; i < nodes.Count; i++) {
                var state = new GraphState(this, nodes[i]);
                _states.Add(state);
                _byId[nodes[i].Id] = state;
                machine.AddState(nodes[i].Name, state);
            }
            for (var i = 0; i < _states.Count; i++) _states[i].Link();
        }

        internal void ReportLoop(GraphState from, int hops) {
            if (!Game.HasRoot) return;
            Game.Log.Error(Channel, "{0}: {1} transitions in one tick, so a loop of transitions that are all true was stopped at '{2}'.", Definition.name, hops, from.Node.Name);
        }
    }
}
