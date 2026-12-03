using System.Collections.Generic;
using BBUnity.Conditions;
using BBUnity.Entities;
using BBUnity.Input;
using BBUnity.StateMachines.Graphs;
using BBUnity.Statistics.Tests;
using BBUnity.Tags;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.StateMachines.Tests {

    /// <summary>
    /// State graphs on a plain machine with a fake host: transitions by priority and any-state rules, action lists with a wait, tags tied to a state,
    /// intents consumed once, animation waits, the loop guard, validation, and a graph next to a code state.
    /// </summary>
    public class StateGraphTests : StatisticTestBase {

        private sealed class FakeHost : IStateGraphHost {
            public EntityModel Model { get; set; }
            public Intent Intent { get; set; }
            public float DeltaTime { get; set; } = 0.02f;
            public readonly Dictionary<string, bool> Flags = new Dictionary<string, bool>();
            public readonly List<string> Played = new List<string>();
            public bool GetEventFlag(string name) { bool v; return Flags.TryGetValue(name, out v) && v; }
            public void SetEventFlag(string name, bool value) { Flags[name] = value; }
            public void PlayAnimation(string state, int layer, float normalizedTime) { Played.Add(state); }
        }

        private sealed class CodeState : State {
            public bool Entered;
            public override void Enter() { Entered = true; }
            public override void Update() { SetState("B"); }
        }

        private StateGraphDefinition NewGraph() {
            var graph = Made(ScriptableObject.CreateInstance<StateGraphDefinition>());
            graph.name = "TestGraph";
            return graph;
        }

        private static StateMachine Start(StateGraphRuntime runtime) {
            var machine = new StateMachine();
            runtime.Build(machine);
            machine.SetState(runtime.Entry.Node.Name, true);
            return machine;
        }

        private static string Current(StateMachine machine) {
            return ((GraphState)machine.CurrentState).Node.Name;
        }

        [Test]
        public void ATransitionFiresWhenItsConditionPasses() {
            using (var game = TestGame.Create()) {
                var graph = NewGraph();
                graph.AddParameter(new GraphParameter("Ready", GraphParameterKind.Bool));
                var a = graph.AddState("A");
                var b = graph.AddState("B");
                a.Transitions.Add(new StateTransition(new ParameterCompare("Ready", ParameterComparison.Equals, 1f), b.Id));
                var runtime = new StateGraphRuntime(graph, new FakeHost());
                var machine = Start(runtime);

                machine.Update();
                Assert.AreEqual("A", Current(machine));

                runtime.Parameters.Set("Ready", 1f);
                machine.Update();
                Assert.AreEqual("B", Current(machine));
            }
        }

        [Test]
        public void TheHighestPriorityPassingTransitionWinsAndATieGoesToTheFirstListed() {
            using (var game = TestGame.Create()) {
                var graph = NewGraph();
                var a = graph.AddState("A");
                var low = graph.AddState("Low");
                var high = graph.AddState("High");
                var first = graph.AddState("First");
                var second = graph.AddState("Second");
                a.Transitions.Add(new StateTransition(null, low.Id, priority: 1));
                a.Transitions.Add(new StateTransition(null, high.Id, priority: 5));
                var machine = Start(new StateGraphRuntime(graph, new FakeHost()));
                machine.Update();
                Assert.AreEqual("High", Current(machine));

                var tie = NewGraph();
                var t = tie.AddState("T");
                var one = tie.AddState("One");
                var two = tie.AddState("Two");
                t.Transitions.Add(new StateTransition(null, one.Id, priority: 3));
                t.Transitions.Add(new StateTransition(null, two.Id, priority: 3));
                var tieMachine = Start(new StateGraphRuntime(tie, new FakeHost()));
                tieMachine.Update();
                Assert.AreEqual("One", Current(tieMachine));
            }
        }

        [Test]
        public void AnAnyStateTransitionFiresFromEveryStateExceptTheExcluded() {
            using (var game = TestGame.Create()) {
                var graph = NewGraph();
                graph.AddParameter(new GraphParameter("Hurt", GraphParameterKind.Bool));
                var idle = graph.AddState("Idle");
                var attack = graph.AddState("Attack");
                var dead = graph.AddState("Dead");
                var stagger = graph.AddState("Stagger");
                graph.AddAnyState(new AnyStateTransition(new StateTransition(new ParameterCompare("Hurt", ParameterComparison.Equals, 1f), stagger.Id, 10), dead.Id));
                var runtime = new StateGraphRuntime(graph, new FakeHost());
                var machine = Start(runtime);

                runtime.Parameters.Set("Hurt", 1f);
                machine.Update();
                Assert.AreEqual("Stagger", Current(machine), "from Idle");

                machine.SetState("Dead");
                machine.Update();
                Assert.AreEqual("Dead", Current(machine), "excluded from Dead");
            }
        }

        [Test]
        public void TimeInStateCountsTheHostsGameTime() {
            using (var game = TestGame.Create()) {
                var graph = NewGraph();
                var a = graph.AddState("A");
                var b = graph.AddState("B");
                a.Transitions.Add(new StateTransition(new TimeInState(0.1f), b.Id));
                var host = new FakeHost { DeltaTime = 0.02f };
                var machine = Start(new StateGraphRuntime(graph, host));

                for (var i = 0; i < 4; i++) machine.Update();
                Assert.AreEqual("A", Current(machine), "0.08 s");

                machine.Update();
                Assert.AreEqual("B", Current(machine), "0.1 s");
            }
        }

        [Test]
        public void HitStopHoldsTheTimer() {
            using (var game = TestGame.Create()) {
                var graph = NewGraph();
                var a = graph.AddState("A");
                var b = graph.AddState("B");
                a.Transitions.Add(new StateTransition(new TimeInState(0.1f), b.Id));
                var host = new FakeHost { DeltaTime = 0f };
                var machine = Start(new StateGraphRuntime(graph, host));

                for (var i = 0; i < 100; i++) machine.Update();

                Assert.AreEqual("A", Current(machine));
            }
        }

        [Test]
        public void EnterActionsRunInOrderAndAWaitHoldsTheRest() {
            using (var game = TestGame.Create()) {
                var graph = NewGraph();
                graph.AddParameter(new GraphParameter("Step", GraphParameterKind.Int));
                var a = graph.AddState("A");
                a.OnEnter.Add(new SetParameter("Step", 1f));
                a.OnEnter.Add(new Wait(0.1f));
                a.OnEnter.Add(new SetParameter("Step", 2f));
                var runtime = new StateGraphRuntime(graph, new FakeHost());
                var machine = Start(runtime);

                Assert.AreEqual(1f, runtime.Parameters.Get("Step"));
                for (var i = 0; i < 4; i++) machine.Update();
                Assert.AreEqual(1f, runtime.Parameters.Get("Step"), "still waiting");

                for (var i = 0; i < 2; i++) machine.Update();
                Assert.AreEqual(2f, runtime.Parameters.Get("Step"), "the wait is over");
            }
        }

        [Test]
        public void ATagAddedByAStateIsRemovedWhenItIsLeftEvenByAnInterrupt() {
            using (var game = TestGame.Create()) {
                var armed = Tag("Armed");
                var graph = NewGraph();
                var a = graph.AddState("A");
                var b = graph.AddState("B");
                a.OnEnter.Add(new AddTag(armed));
                var model = Model(game);
                var machine = Start(new StateGraphRuntime(graph, new FakeHost { Model = model }));

                Assert.IsTrue(model.Tags.Has(armed));

                machine.SetState("B");

                Assert.IsFalse(model.Tags.Has(armed));
            }
        }

        [Test]
        public void APressIsConsumedByTheFirstTransitionThatReadsIt() {
            using (var game = TestGame.Create()) {
                var jump = Tag("Jump");
                var graph = NewGraph();
                var a = graph.AddState("A");
                var first = graph.AddState("First");
                var second = graph.AddState("Second");
                a.Transitions.Add(new StateTransition(new IntentPressed(jump), first.Id, 2));
                a.Transitions.Add(new StateTransition(new IntentPressed(jump), second.Id, 1));
                var intent = new Intent();
                intent.Press(jump);
                intent.Latch(0.02f);
                var machine = Start(new StateGraphRuntime(graph, new FakeHost { Intent = intent }));

                machine.Update();

                Assert.AreEqual("First", Current(machine));
                Assert.IsFalse(intent.TryConsume(jump), "the press was used up");
            }
        }

        [Test]
        public void ATransitionCanWaitForTheAnimationToEnd() {
            using (var game = TestGame.Create()) {
                var graph = NewGraph();
                var a = graph.AddState("A");
                var b = graph.AddState("B");
                a.OnEnter.Add(new PlayAnimation("Swing"));
                a.Transitions.Add(new StateTransition(null, b.Id, 0, TransitionWait.AfterAnimationEnd));
                var host = new FakeHost();
                var machine = Start(new StateGraphRuntime(graph, host));

                machine.Update();
                Assert.AreEqual("A", Current(machine));
                CollectionAssert.AreEqual(new[] { "Swing" }, host.Played);

                host.SetEventFlag(GraphState.Flags.AnimationEnded, true);
                machine.Update();
                Assert.AreEqual("B", Current(machine));
            }
        }

        [Test]
        public void ALoopOfTransitionsThatAreAllTrueIsStoppedByTheGuard() {
            using (var game = TestGame.Create()) {
                var graph = NewGraph();
                graph.AddParameter(new GraphParameter("Entered", GraphParameterKind.Int));
                var a = graph.AddState("A");
                var b = graph.AddState("B");
                a.Transitions.Add(new StateTransition(null, b.Id));
                b.Transitions.Add(new StateTransition(null, a.Id));
                a.OnEnter.Add(new SetParameter("Entered", 1f, add: true));
                b.OnEnter.Add(new SetParameter("Entered", 1f, add: true));
                graph.SetMaxTransitionsPerTick(8);
                var runtime = new StateGraphRuntime(graph, new FakeHost());
                var machine = Start(runtime);

                machine.Update();

                // Entered once at the start, then at most 8 hops.
                Assert.LessOrEqual(runtime.Parameters.Get("Entered"), 9f);
                Assert.AreEqual(9f, runtime.Parameters.Get("Entered"));
            }
        }

        [Test]
        public void ACodeStateCanTransitionToAGraphState() {
            using (var game = TestGame.Create()) {
                var graph = NewGraph();
                var b = graph.AddState("B");
                var runtime = new StateGraphRuntime(graph, new FakeHost());
                var machine = new StateMachine();
                var code = new CodeState();
                machine.AddState("Code", code);
                runtime.Build(machine);

                machine.SetState("Code");
                machine.Update();

                Assert.IsTrue(code.Entered);
                Assert.AreEqual("B", Current(machine));
            }
        }

        [Test]
        public void ValidationFindsTheCommonMistakes() {
            var graph = NewGraph();
            var problems = new List<string>();
            graph.Validate(problems);
            Assert.AreEqual(1, problems.Count, "no states");

            var a = graph.AddState("A");
            graph.AddState("A");
            a.Transitions.Add(new StateTransition(null, Identity.UniqueId.FromKey("test.nowhere")));
            a.OnEnter.Add(null);
            problems.Clear();
            graph.Validate(problems);

            Assert.AreEqual(3, problems.Count, string.Join("\n", problems));
        }

        [Test]
        public void ARoundTripOfAGoodGraphHasNoProblemsAndAnOutline() {
            var graph = NewGraph();
            var a = graph.AddState("Idle");
            var b = graph.AddState("Run");
            a.Transitions.Add(new StateTransition(new TimeInState(1f), b.Id, 2));

            var problems = new List<string>();
            graph.Validate(problems);

            Assert.IsEmpty(problems);
            StringAssert.Contains("> Idle", graph.Outline());
            StringAssert.Contains("TimeInState -> Run [2]", graph.Outline());
        }

        private EntityModel Model(TestGame game) {
            return Build(game, Entity(new Statistics.StatisticEntry[0]));
        }
    }
}
