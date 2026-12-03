using System.Collections.Generic;
using System.Linq;
using BBUnity.Identity;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BBUnity.Tests {

    public class TickServiceTests {

        private sealed class Probe : ITickable {
            public readonly string Name;
            public readonly List<string> Log;
            public readonly List<TickInfo> Infos = new List<TickInfo>();
            public System.Action<TickInfo> OnTick;
            public Probe(string name, List<string> log) { Name = name; Log = log; }
            public void Tick(in TickInfo info) {
                Infos.Add(info);
                Log?.Add(Name);
                OnTick?.Invoke(info);
            }
        }

        private sealed class Counter : ITickable {
            public int Count;
            public void Tick(in TickInfo info) { Count++; }
        }

        private ManualClockSource _source;
        private GameClock _clock;
        private TickService _ticks;
        private List<string> _log;

        [SetUp]
        public void SetUp() {
            _source = new ManualClockSource(0.1f, 0.02f);
            _clock = new GameClock(_source);
            _ticks = new TickService(_clock);
            _log = new List<string>();
        }

        private Probe P(string name) { return new Probe(name, _log); }

        // ---- order ----

        [Test]
        public void Phases_run_in_the_order_of_the_tick_table_whatever_order_they_were_registered_in() {
            _ticks.Register(P("late"), TickPhase.Late, TickRate.EveryTick);
            _ticks.Register(P("movement"), TickPhase.Movement, TickRate.EveryTick);
            _ticks.Register(P("input"), TickPhase.InputLatch, TickRate.EveryTick);
            _ticks.Register(P("states"), TickPhase.States, TickRate.EveryTick);
            _ticks.Register(P("brains"), TickPhase.Brains, TickRate.EveryTick);

            _ticks.RunFixedTick();

            Assert.That(_log, Is.EqualTo(new[] { "input", "brains", "states", "movement", "late" }));
        }

        [Test]
        public void Objects_in_one_phase_run_in_registration_order() {
            _ticks.Register(P("a"), TickPhase.States, TickRate.EveryTick);
            _ticks.Register(P("b"), TickPhase.States, TickRate.EveryTick);
            _ticks.Register(P("c"), TickPhase.States, TickRate.EveryTick);
            _ticks.RunFixedTick();
            Assert.That(_log, Is.EqualTo(new[] { "a", "b", "c" }));
        }

        [Test]
        public void Presentation_runs_every_frame_and_not_on_the_fixed_tick() {
            _ticks.Register(P("view"), TickPhase.Presentation, TickRate.EveryTick);
            _ticks.Register(P("sim"), TickPhase.States, TickRate.EveryTick);

            _ticks.RunFixedTick();
            Assert.That(_log, Is.EqualTo(new[] { "sim" }));
            _ticks.RunFrame();
            Assert.That(_log, Is.EqualTo(new[] { "sim", "view" }));
        }

        [Test]
        public void The_service_counts_ticks_and_frames_on_the_clock() {
            _ticks.RunFixedTick();
            _ticks.RunFixedTick();
            _ticks.RunFrame();
            Assert.That(_clock.TickCount, Is.EqualTo(2));
            Assert.That(_clock.FrameCount, Is.EqualTo(1));
            Assert.That(_clock.GameTime, Is.EqualTo(0.1).Within(1e-6));
        }

        // ---- rates ----

        [Test]
        public void An_every_tick_object_gets_the_fixed_delta_each_tick() {
            var probe = P("p");
            _ticks.Register(probe, TickPhase.States, TickRate.EveryTick);
            _ticks.RunFixedTick();
            _ticks.RunFixedTick();
            Assert.That(probe.Infos.Count, Is.EqualTo(2));
            Assert.That(probe.Infos[0].Delta, Is.EqualTo(0.02f).Within(1e-6f));
            Assert.That(probe.Infos[0].Skipped, Is.EqualTo(1));
            Assert.That(probe.Infos[1].Tick, Is.EqualTo(2));
        }

        [Test]
        public void An_every_n_object_runs_once_in_n_ticks_and_gets_the_delta_of_the_ticks_it_skipped() {
            var probe = P("slow");
            _ticks.Register(probe, TickPhase.Brains, TickRate.EveryN(4));
            for (var i = 0; i < 20; i++) _ticks.RunFixedTick();

            Assert.That(probe.Infos.Count, Is.EqualTo(5));
            var total = probe.Infos.Sum(i => i.Delta);
            var skipped = probe.Infos.Sum(i => i.Skipped);
            Assert.That(skipped, Is.EqualTo(20));
            Assert.That(total, Is.EqualTo(0.4f).Within(1e-5f));
            Assert.That(probe.Infos.Skip(1).All(i => i.Skipped == 4), Is.True);
        }

        [Test]
        public void The_first_run_of_an_every_n_object_covers_the_time_since_it_registered() {
            _ticks.RunFixedTick();
            _ticks.RunFixedTick();
            var probe = P("late");
            _ticks.Register(probe, TickPhase.Brains, TickRate.EveryN(3));
            for (var i = 0; i < 6; i++) _ticks.RunFixedTick();
            Assert.That(probe.Infos.Sum(i => i.Skipped), Is.LessThanOrEqualTo(6));
            Assert.That(probe.Infos[0].Skipped, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void An_every_n_rate_below_one_is_rejected() {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => TickRate.EveryN(0));
        }

        // ---- stagger ----

        private List<long> RunTicksFor(UniqueId owner, int n, int total) {
            var service = new TickService(new GameClock(new ManualClockSource()));
            var probe = new Probe("x", null);
            service.Register(probe, TickPhase.Brains, TickRate.EveryN(n), owner);
            for (var i = 0; i < total; i++) service.RunFixedTick();
            return probe.Infos.Select(i => i.Tick).ToList();
        }

        [Test]
        public void The_stagger_offset_comes_from_the_owner_id_and_is_the_same_every_run() {
            var id = UniqueId.FromKey("base.goblin");
            Assert.That(RunTicksFor(id, 5, 30), Is.EqualTo(RunTicksFor(id, 5, 30)));
        }

        [Test]
        public void Different_owners_are_spread_across_the_ticks() {
            var firstTicks = new HashSet<long>();
            for (var i = 0; i < 40; i++) firstTicks.Add(RunTicksFor(UniqueId.FromKey("base.enemy_" + i), 5, 10)[0]);
            Assert.That(firstTicks.Count, Is.GreaterThan(2));
            Assert.That(firstTicks.All(t => t >= 1 && t <= 5), Is.True);
        }

        [Test]
        public void With_no_owner_the_offset_is_zero() {
            var ticks = RunTicksFor(default, 4, 12);
            Assert.That(ticks, Is.EqualTo(new long[] { 4, 8, 12 }));
        }

        // ---- sleep ----

        [Test]
        public void A_sleeping_object_is_in_no_list_and_never_runs_until_woken() {
            var probe = P("sleeper");
            var handle = _ticks.Register(probe, TickPhase.Brains, TickRate.Asleep);
            Assert.That(_ticks.ActiveCount(TickPhase.Brains), Is.EqualTo(0));
            for (var i = 0; i < 5; i++) _ticks.RunFixedTick();
            Assert.That(probe.Infos, Is.Empty);

            handle.SetRate(TickRate.EveryTick);
            Assert.That(_ticks.ActiveCount(TickPhase.Brains), Is.EqualTo(1));
            _ticks.RunFixedTick();
            Assert.That(probe.Infos.Count, Is.EqualTo(1));
            Assert.That(probe.Infos[0].Skipped, Is.EqualTo(1));   // waking does not replay the time it slept through
        }

        [Test]
        public void Putting_an_object_to_sleep_takes_it_out_of_the_list() {
            var probe = P("p");
            var handle = _ticks.Register(probe, TickPhase.Brains, TickRate.EveryTick);
            _ticks.RunFixedTick();
            handle.SetRate(TickRate.Asleep);
            Assert.That(_ticks.ActiveCount(TickPhase.Brains), Is.EqualTo(0));
            _ticks.RunFixedTick();
            Assert.That(probe.Infos.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_woken_object_keeps_its_place_in_registration_order() {
            var a = P("a");
            var handleA = _ticks.Register(a, TickPhase.States, TickRate.Asleep);
            _ticks.Register(P("b"), TickPhase.States, TickRate.EveryTick);
            handleA.SetRate(TickRate.EveryTick);
            _ticks.RunFixedTick();
            Assert.That(_log, Is.EqualTo(new[] { "a", "b" }));
        }

        // ---- changes during a tick ----

        [Test]
        public void Unregistering_stops_an_object_and_is_harmless_twice() {
            var probe = P("p");
            var handle = _ticks.Register(probe, TickPhase.States, TickRate.EveryTick);
            _ticks.RunFixedTick();
            handle.Unregister();
            handle.Unregister();
            _ticks.RunFixedTick();
            Assert.That(probe.Infos.Count, Is.EqualTo(1));
            Assert.That(handle.IsRegistered, Is.False);
            Assert.That(default(TickHandle).IsRegistered, Is.False);
        }

        [Test]
        public void An_object_can_unregister_another_during_the_tick_and_the_other_does_not_run_later_in_it() {
            var first = P("first");
            var second = P("second");
            TickHandle secondHandle = default;
            first.OnTick = info => secondHandle.Unregister();
            _ticks.Register(first, TickPhase.States, TickRate.EveryTick);
            secondHandle = _ticks.Register(second, TickPhase.States, TickRate.EveryTick);

            _ticks.RunFixedTick();

            Assert.That(_log, Is.EqualTo(new[] { "first" }));
            Assert.That(_ticks.ActiveCount(TickPhase.States), Is.EqualTo(1));
        }

        [Test]
        public void An_object_registered_during_a_tick_starts_on_the_next_one() {
            var late = P("new");
            var parent = P("parent");
            var added = false;
            parent.OnTick = info => {
                if (added) return;
                added = true;
                _ticks.Register(late, TickPhase.States, TickRate.EveryTick);
            };
            _ticks.Register(parent, TickPhase.States, TickRate.EveryTick);

            _ticks.RunFixedTick();
            Assert.That(_log, Is.EqualTo(new[] { "parent" }));
            _ticks.RunFixedTick();
            Assert.That(_log, Is.EqualTo(new[] { "parent", "parent", "new" }));
        }

        [Test]
        public void An_object_can_put_itself_to_sleep_during_its_tick() {
            var probe = P("p");
            TickHandle handle = default;
            probe.OnTick = info => handle.SetRate(TickRate.Asleep);
            handle = _ticks.Register(probe, TickPhase.Brains, TickRate.EveryTick);
            _ticks.RunFixedTick();
            _ticks.RunFixedTick();
            Assert.That(probe.Infos.Count, Is.EqualTo(1));
            Assert.That(_ticks.ActiveCount(TickPhase.Brains), Is.EqualTo(0));
        }

        [Test]
        public void Ending_a_lifetime_unregisters_the_object() {
            var life = Lifetime.CreateRoot(LifetimeKind.Entity);
            var probe = P("p");
            _ticks.Register(probe, TickPhase.States, TickRate.EveryTick, default, life);
            _ticks.RunFixedTick();
            life.End();
            _ticks.RunFixedTick();
            Assert.That(probe.Infos.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_tickable_that_throws_is_logged_and_the_others_still_run() {
            var thrower = P("thrower");
            thrower.OnTick = info => throw new System.InvalidOperationException("tick broke");
            _ticks.Register(thrower, TickPhase.States, TickRate.EveryTick);
            _ticks.Register(P("ok"), TickPhase.States, TickRate.EveryTick);
            using (var failures = new FailureCapture()) {
                _ticks.RunFixedTick();
                Assert.That(failures.Messages, Has.Some.Match("tick broke"));
            }
            Assert.That(_log, Is.EqualTo(new[] { "thrower", "ok" }));
        }

        [Test]
        public void A_null_tickable_is_rejected() {
            Assert.Throws<System.ArgumentNullException>(() => _ticks.Register(null, TickPhase.States, TickRate.EveryTick));
        }

        // ---- cost ----

        [Test]
        public void Running_a_tick_allocates_nothing() {
            var counter = new Counter();
            _ticks.Register(counter, TickPhase.States, TickRate.EveryTick);
            _ticks.Register(counter, TickPhase.Brains, TickRate.EveryN(3), UniqueId.FromKey("base.a"));
            var ticks = _ticks;
            AllocationAssert.AssertNoAllocations(() => {
                ticks.RunFixedTick();
                ticks.RunFrame();
            });
            Assert.That(counter.Count, Is.GreaterThan(0));
        }
    }
}
