using System.Collections.Generic;
using BBUnity.Conditions;
using BBUnity.Identity;
using BBUnity.Localization;
using BBUnity.TestSupport;
using NUnit.Framework;

namespace BBUnity.Conditions.Tests {

    public class OutcomeRunnerTests {

        private sealed class Record : Outcome {
            public readonly string Name;
            public readonly List<string> Log;
            public int ExecuteCount;
            public Record(List<string> log, string name) { Log = log; Name = name; }
            public override void Execute(OutcomeContext context) { ExecuteCount++; Log.Add(Name); }
            public override TextArguments Describe(OutcomeContext context) { return new TextArguments().With("name", Name); }
        }

        private sealed class Counter : Outcome {
            public int Count;
            public override void Execute(OutcomeContext context) { Count++; }
        }

        private ManualClockSource _source;
        private GameClock _clock;
        private OutcomeRunner _runner;
        private Lifetime _level;
        private OutcomeContext _context;
        private List<string> _log;

        [SetUp]
        public void SetUp() {
            _source = new ManualClockSource(0.5f, 0.02f);
            _clock = new GameClock(_source);
            _runner = new OutcomeRunner(_clock);
            _level = Lifetime.CreateRoot(LifetimeKind.Level);
            _context = new OutcomeContext { Lifetime = _level, Clock = _clock, Random = new RandomService(42, 1, 1), Source = UniqueId.FromKey("test.source") };
            _log = new List<string>();
        }

        private Record R(string name) { return new Record(_log, name); }

        private void Advance(int frames = 1) {
            for (var i = 0; i < frames; i++) {
                _clock.AdvanceFrame();
                _runner.Tick();
            }
        }

        // ---- sequencing ----

        [Test]
        public void Instant_outcomes_run_in_order_within_one_step() {
            var run = _runner.Start(new Outcome[] { R("a"), R("b"), R("c") }, _context);
            Assert.That(_log, Is.EqualTo(new[] { "a", "b", "c" }));
            Assert.That(run.IsFinished, Is.True);
            Assert.That(_runner.ActiveCount, Is.EqualTo(0));
        }

        [Test]
        public void A_delay_holds_the_list_until_the_game_clock_has_moved_on() {
            var run = _runner.Start(new Outcome[] { R("before"), new Delay(1f), R("after") }, _context);
            Assert.That(_log, Is.EqualTo(new[] { "before" }));
            Assert.That(run.IsFinished, Is.False);

            Advance();            // 0.5 s
            Assert.That(_log, Is.EqualTo(new[] { "before" }));
            Advance();            // 1.0 s
            Assert.That(_log, Is.EqualTo(new[] { "before", "after" }));
            Assert.That(run.IsFinished, Is.True);
        }

        [Test]
        public void A_delay_does_not_run_down_while_the_game_is_paused() {
            _runner.Start(new Outcome[] { new Delay(0.5f), R("after") }, _context);
            _source.FrameDelta = 0f;
            Advance(20);
            Assert.That(_log, Is.Empty);
            _source.FrameDelta = 0.5f;
            Advance();
            Assert.That(_log, Is.EqualTo(new[] { "after" }));
        }

        [Test]
        public void A_sequence_runs_its_steps_inline_and_a_delay_inside_it_holds_the_rest_of_the_list() {
            var sequence = new Sequence(R("s1"), new Delay(0.5f), R("s2"));
            _runner.Start(new Outcome[] { R("first"), sequence, R("last") }, _context);
            Assert.That(_log, Is.EqualTo(new[] { "first", "s1" }));
            Advance();
            Assert.That(_log, Is.EqualTo(new[] { "first", "s1", "s2", "last" }));
        }

        [Test]
        public void Several_runs_wait_independently() {
            var slow = _runner.Start(new Outcome[] { new Delay(2f), R("slow") }, _context);
            var fast = _runner.Start(new Outcome[] { new Delay(0.5f), R("fast") }, _context);
            Assert.That(_runner.ActiveCount, Is.EqualTo(2));
            Advance();
            Assert.That(_log, Is.EqualTo(new[] { "fast" }));
            Advance(3);
            Assert.That(_log, Is.EqualTo(new[] { "fast", "slow" }));
            Assert.That(slow.IsFinished && fast.IsFinished, Is.True);
        }

        [Test]
        public void An_empty_or_null_list_finishes_at_once() {
            Assert.That(_runner.Start(new Outcome[0], _context).IsFinished, Is.True);
            Assert.That(_runner.Start(null, _context).IsFinished, Is.True);
        }

        // ---- cancellation ----

        [Test]
        public void A_delayed_outcome_is_cancelled_when_its_level_lifetime_ends() {
            var run = _runner.Start(new Outcome[] { new Delay(1f), R("never") }, _context);
            _level.End();
            Advance(10);
            Assert.That(_log, Is.Empty);
            Assert.That(run.WasCancelled, Is.True);
            Assert.That(_runner.ActiveCount, Is.EqualTo(0));
        }

        [Test]
        public void Cancelling_stops_what_has_not_run_and_does_not_undo_what_has() {
            _runner.Start(new Outcome[] { R("done"), new Delay(1f), R("skipped") }, _context);
            _level.End();
            Advance(5);
            Assert.That(_log, Is.EqualTo(new[] { "done" }));
        }

        [Test]
        public void Starting_under_an_ended_lifetime_executes_nothing() {
            _level.End();
            var run = _runner.Start(new Outcome[] { R("never") }, _context);
            Assert.That(_log, Is.Empty);
            Assert.That(run.WasCancelled, Is.True);
        }

        [Test]
        public void Cancel_by_lifetime_stops_only_that_lifetimes_runs() {
            var other = Lifetime.CreateRoot(LifetimeKind.Level);
            var otherContext = new OutcomeContext { Lifetime = other, Clock = _clock };
            _runner.Start(new Outcome[] { new Delay(1f), R("level") }, _context);
            _runner.Start(new Outcome[] { new Delay(1f), R("other") }, otherContext);

            Assert.That(_runner.Cancel(_level), Is.EqualTo(1));
            Advance(3);
            Assert.That(_log, Is.EqualTo(new[] { "other" }));
        }

        [Test]
        public void A_parent_lifetime_ending_cancels_runs_of_its_children() {
            var session = Lifetime.CreateRoot(LifetimeKind.Session);
            var level = session.CreateChild(LifetimeKind.Level);
            _context.Lifetime = level;
            _runner.Start(new Outcome[] { new Delay(1f), R("never") }, _context);
            session.End();
            Advance(5);
            Assert.That(_log, Is.Empty);
        }

        [Test]
        public void A_run_with_no_lifetime_is_never_cancelled() {
            _context.Lifetime = null;
            _runner.Start(new Outcome[] { new Delay(0.5f), R("ran") }, _context);
            Advance();
            Assert.That(_log, Is.EqualTo(new[] { "ran" }));
        }

        // ---- random choice ----

        private RandomChoice Choice(bool keyed, string a, string b) {
            return new RandomChoice(keyed,
                new RandomChoice.Choice { Outcome = R(a), Weight = 1f },
                new RandomChoice.Choice { Outcome = R(b), Weight = 1f });
        }

        [Test]
        public void A_keyed_random_choice_always_picks_the_same_outcome_for_the_same_source() {
            var choice = Choice(true, "left", "right");
            var first = choice.Pick(_context);
            for (var i = 0; i < 20; i++) Assert.That(choice.Pick(_context), Is.SameAs(first));
        }

        [Test]
        public void A_keyed_choice_does_not_depend_on_other_random_use() {
            var choice = Choice(true, "left", "right");
            var expected = (choice.Pick(_context) as Record).Name;
            _context.Random.Stream("Combat").NextULong();
            _context.Random.Cosmetic.NextULong();
            Assert.That((choice.Pick(_context) as Record).Name, Is.EqualTo(expected));
        }

        [Test]
        public void Different_sources_spread_across_the_choices() {
            var choice = Choice(true, "left", "right");
            var seen = new HashSet<string>();
            for (var i = 0; i < 40; i++) {
                _context.Source = UniqueId.FromKey("test.source." + i);
                seen.Add((choice.Pick(_context) as Record).Name);
            }
            Assert.That(seen.Count, Is.EqualTo(2));
        }

        [Test]
        public void A_stream_choice_follows_the_seeded_stream() {
            string Sequence(ulong seed) {
                var context = new OutcomeContext { Random = new RandomService(seed, 1) };
                var choice = Choice(false, "l", "r");
                var text = "";
                for (var i = 0; i < 20; i++) text += (choice.Pick(context) as Record).Name;
                return text;
            }
            Assert.That(Sequence(3), Is.EqualTo(Sequence(3)));
        }

        [Test]
        public void Weights_decide_the_odds_and_a_zero_weight_is_never_picked() {
            var choice = new RandomChoice(false,
                new RandomChoice.Choice { Outcome = R("never"), Weight = 0f },
                new RandomChoice.Choice { Outcome = R("always"), Weight = 5f });
            for (var i = 0; i < 50; i++) Assert.That((choice.Pick(_context) as Record).Name, Is.EqualTo("always"));
        }

        [Test]
        public void The_chosen_outcome_runs_in_a_list_and_nothing_is_picked_without_options_or_a_random_service() {
            _runner.Start(new Outcome[] { new RandomChoice(true, new RandomChoice.Choice { Outcome = R("only"), Weight = 1f }), R("after") }, _context);
            Assert.That(_log, Is.EqualTo(new[] { "only", "after" }));

            _log.Clear();
            _runner.Start(new Outcome[] { new RandomChoice(), R("after") }, _context);
            _context.Random = null;
            _runner.Start(new Outcome[] { new RandomChoice(true, new RandomChoice.Choice { Outcome = R("x"), Weight = 1f }), R("after") }, _context);
            Assert.That(_log, Is.EqualTo(new[] { "after", "after" }));
        }

        [Test]
        public void A_delay_can_be_a_chosen_outcome() {
            var choice = new RandomChoice(true, new RandomChoice.Choice { Outcome = new Delay(0.5f), Weight = 1f });
            _runner.Start(new Outcome[] { choice, R("after") }, _context);
            Assert.That(_log, Is.Empty);
            Advance();
            Assert.That(_log, Is.EqualTo(new[] { "after" }));
        }

        // ---- describe ----

        [Test]
        public void Describe_returns_values_and_executes_nothing() {
            var record = R("fang");
            var args = record.Describe(_context);
            Assert.That(record.ExecuteCount, Is.EqualTo(0));
            Assert.That(_log, Is.Empty);
            TextArgument name;
            Assert.That(args.TryGet("name", out name), Is.True);
            Assert.That(name.Text, Is.EqualTo("fang"));
        }

        [Test]
        public void An_outcome_that_cannot_describe_itself_returns_nothing() {
            Assert.That(new Delay(1f).Describe(_context).Count, Is.EqualTo(0));
        }

        // ---- allocation ----

        [Test]
        public void Starting_and_running_a_list_allocates_nothing_after_warm_up() {
            var counter = new Counter();
            var list = new Outcome[] { counter, new Delay(0.5f), counter };
            var runner = _runner;
            var context = _context;
            AllocationAssert.AssertNoAllocations(() => {
                runner.Start(list, context);
                _clock.AdvanceFrame();
                runner.Tick();
            });
        }
    }
}
