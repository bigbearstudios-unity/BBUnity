using System.Collections.Generic;

namespace BBUnity.StateMachines.Graphs {

    /// <summary>
    /// A state of a graph, running inside an ordinary <see cref="StateMachine"/> next to code states. Entering runs its <c>OnEnter</c> list (a
    /// <c>Wait</c> holds the rest); each tick it runs the <c>OnUpdate</c> actions and checks its transitions: the graph's any-state transitions first,
    /// then its own, highest priority first and the earlier one on a tie. A transition that fires can chain into the next state's transitions in the
    /// same tick, up to the graph's <c>MaxTransitionsPerTick</c>; a longer chain is a loop, which is stopped and logged. Leaving ends running
    /// actions, runs <c>OnExit</c> and removes every tag the state granted.
    /// </summary>
    public sealed class GraphState : State {

        private sealed class Edge {
            public StateTransition Transition;
            public GraphState Target;
        }

        private readonly StateGraphRuntime _runtime;
        private readonly List<Edge> _any = new List<Edge>();
        private readonly List<Edge> _own = new List<Edge>();
        private int _enterCursor;
        private float _enterElapsed;
        private bool _enterRunning;

        internal GraphState(StateGraphRuntime runtime, StateNode node) {
            _runtime = runtime;
            Node = node;
        }

        public StateNode Node { get; }

        /// <summary>Game seconds since this state was entered.</summary>
        public float TimeInState { get; private set; }

        public StateGraphRuntime Runtime => _runtime;

        // Resolves transition targets once all states exist, and puts the lists in the order they are checked in.
        internal void Link() {
            _own.Clear();
            _any.Clear();
            var definition = _runtime.Definition;
            for (var i = 0; i < Node.Transitions.Count; i++) AddLink(_own, Node.Transitions[i]);
            SortByPriority(_own);

            for (var i = 0; i < definition.AnyState.Count; i++) {
                var any = definition.AnyState[i];
                if (any == null || any.Transition == null) continue;
                var excluded = false;
                for (var e = 0; e < any.Except.Count; e++) {
                    if (any.Except[e].Equals(Node.Id)) excluded = true;
                }
                if (!excluded) AddLink(_any, any.Transition);
            }
            SortByPriority(_any);
        }

        private void AddLink(List<Edge> into, StateTransition transition) {
            if (transition == null) return;
            var target = _runtime.StateFor(transition.Target);
            if (target != null) into.Add(new Edge { Transition = transition, Target = target });
        }

        // A stable insertion sort (higher priority first, the listed order kept on a tie): the lists are short and this allocates nothing.
        private static void SortByPriority(List<Edge> links) {
            for (var i = 1; i < links.Count; i++) {
                var item = links[i];
                var j = i - 1;
                while (j >= 0 && links[j].Transition.Priority < item.Transition.Priority) {
                    links[j + 1] = links[j];
                    j--;
                }
                links[j + 1] = item;
            }
        }

        // ---- the machine's calls ----

        public override void Enter() {
            TimeInState = 0f;
            _enterCursor = 0;
            _enterElapsed = 0f;
            _enterRunning = false;
            _runtime.Host.SetEventFlag(Flags.AnimationEnded, false);
            RunEnter(0f);
        }

        public override void Exit() {
            var context = Context(0f);
            if (_enterRunning && _enterCursor < Node.OnEnter.Count) Node.OnEnter[_enterCursor].End(context);
            _enterRunning = false;
            _enterCursor = Node.OnEnter.Count;
            for (var i = 0; i < Node.OnUpdate.Count; i++) { if (Node.OnUpdate[i] != null) Node.OnUpdate[i].End(context); }
            for (var i = 0; i < Node.OnExit.Count; i++) {
                var action = Node.OnExit[i];
                if (action != null) { action.Begin(context); action.End(context); }
            }
            var model = _runtime.Host.Model;
            if (model != null) model.Tags.RemoveAll(Node.Id);
        }

        public override void Update() {
            var delta = _runtime.Host.DeltaTime;
            TimeInState += delta;
            RunEnter(delta);

            var context = Context(0f);
            for (var i = 0; i < Node.OnUpdate.Count; i++) {
                var action = Node.OnUpdate[i];
                if (action != null) action.Tick(context, delta);
            }

            // Transitions, chaining into the next state's in the same tick, up to the loop guard.
            var current = this;
            var hops = 0;
            while (current != null) {
                var next = current.FindTransition();
                if (next == null) break;
                if (++hops > _runtime.Definition.MaxTransitionsPerTick) {
                    _runtime.ReportLoop(current, hops - 1);
                    break;
                }
                StateMachine.SetState(next.Node.Name, next == current);
                current = StateMachine.CurrentState as GraphState;
                if (current != null && current._runtime != _runtime) break;
            }
        }

        // Runs the enter list from the cursor on: instant actions at once, a timed one until it says it is done.
        private void RunEnter(float delta) {
            var actions = Node.OnEnter;
            var context = Context(_enterElapsed);
            while (_enterCursor < actions.Count) {
                var action = actions[_enterCursor];
                if (action == null) { _enterCursor++; continue; }
                bool finished;
                if (!_enterRunning) {
                    _enterRunning = true;
                    _enterElapsed = 0f;
                    context = Context(0f);
                    finished = action.Begin(context);
                } else {
                    _enterElapsed += delta;
                    context = Context(_enterElapsed);
                    finished = action.Tick(context, delta);
                    delta = 0f;
                }
                if (!finished) return;
                _enterRunning = false;
                _enterCursor++;
            }
        }

        private StateActionContext Context(float elapsed) {
            var context = _runtime.Actions;
            context.State = this;
            context.Runtime = _runtime;
            context.Elapsed = elapsed;
            return context;
        }

        // The first transition that fires from here: the any-state ones, then this state's own.
        private GraphState FindTransition() {
            var target = Check(_any);
            return target ?? Check(_own);
        }

        private GraphState Check(List<Edge> links) {
            if (links.Count == 0) return null;
            var context = _runtime.Conditions;
            context.State = this;
            context.Self = _runtime.Host.Model;
            for (var i = 0; i < links.Count; i++) {
                var transition = links[i].Transition;
                if (links[i].Target == this && links == _any) continue;
                if (transition.Wait == TransitionWait.AfterAnimationEnd && !_runtime.Host.GetEventFlag(Flags.AnimationEnded)) continue;
                if (transition.Condition != null && !transition.Condition.Evaluate(context).Passed) continue;
                return links[i].Target;
            }
            return null;
        }

        /// <summary>Names of the animation flags the graph reads.</summary>
        public static class Flags {
            public const string AnimationEnded = BBUnity.Entities.StateController.AnimationEndedEventName;
        }
    }
}
