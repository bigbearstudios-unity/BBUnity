using BBUnity.Identity;
using NUnit.Framework;

namespace BBUnity.Tests {
    public class GameClockTests {

        private ManualClockSource _source;
        private GameClock _clock;

        [SetUp]
        public void SetUp() {
            _source = new ManualClockSource(0.1f, 0.02f);
            _clock = new GameClock(_source);
        }

        private static UniqueId Owner(string key) { return UniqueId.FromKey("test." + key); }

        [Test]
        public void Game_time_sums_frame_deltas_and_stands_still_when_the_delta_is_zero() {
            _clock.AdvanceFrame();
            _clock.AdvanceFrame();
            Assert.That(_clock.GameTime, Is.EqualTo(0.2).Within(1e-6));
            _source.FrameDelta = 0f;
            _clock.AdvanceFrame();
            Assert.That(_clock.GameTime, Is.EqualTo(0.2).Within(1e-6));
            Assert.That(_clock.FrameCount, Is.EqualTo(3));
        }

        [Test]
        public void Ticks_are_counted_apart_from_frames() {
            _clock.AdvanceFrame();
            _clock.AdvanceTick();
            _clock.AdvanceTick();
            _clock.AdvanceTick();
            Assert.That(_clock.TickCount, Is.EqualTo(3));
            Assert.That(_clock.FrameCount, Is.EqualTo(1));
        }

        [Test]
        public void An_entity_scale_multiplies_the_global_delta() {
            var stack = new TimeScaleStack(_clock);
            Assert.That(_clock.DeltaFor(stack), Is.EqualTo(0.1f));
            stack.Push(Owner("slow"), 0.5f);
            Assert.That(_clock.DeltaFor(stack), Is.EqualTo(0.05f).Within(1e-6f));
            Assert.That(_clock.FixedDeltaFor(stack), Is.EqualTo(0.01f).Within(1e-6f));
            Assert.That(_clock.DeltaFor(null), Is.EqualTo(0.1f));
        }

        [Test]
        public void A_paused_global_delta_freezes_everyone() {
            var stack = new TimeScaleStack(_clock);
            stack.Push(Owner("fast"), 2f);
            _source.FrameDelta = 0f;
            Assert.That(_clock.DeltaFor(stack), Is.EqualTo(0f));
        }

        [Test]
        public void Stacked_scales_multiply_and_popping_one_restores_the_other() {
            var stack = new TimeScaleStack(_clock);
            var a = stack.Push(Owner("a"), 0.5f);
            var b = stack.Push(Owner("b"), 0.5f);
            Assert.That(stack.TimeScale, Is.EqualTo(0.25f));

            Assert.That(stack.Remove(a), Is.True);
            Assert.That(stack.TimeScale, Is.EqualTo(0.5f));
            Assert.That(stack.Remove(a), Is.False);

            stack.Remove(b);
            Assert.That(stack.TimeScale, Is.EqualTo(1f));
            Assert.That(stack.Count, Is.EqualTo(0));
        }

        [Test]
        public void A_zero_scale_freezes_and_can_be_removed_again() {
            var stack = new TimeScaleStack(_clock);
            var half = stack.Push(Owner("half"), 0.5f);
            var stop = stack.Push(Owner("stop"), 0f);
            Assert.That(_clock.DeltaFor(stack), Is.EqualTo(0f));
            stack.Remove(stop);
            Assert.That(stack.TimeScale, Is.EqualTo(0.5f));
            Assert.That(stack.Remove(half), Is.True);
        }

        [Test]
        public void Remove_by_owner_removes_all_of_that_owners_entries() {
            var stack = new TimeScaleStack(_clock);
            var owner = Owner("effect");
            stack.Push(owner, 0.5f);
            stack.Push(owner, 0.5f);
            stack.Push(Owner("other"), 2f);
            Assert.That(stack.RemoveOwner(owner), Is.EqualTo(2));
            Assert.That(stack.TimeScale, Is.EqualTo(2f));
            Assert.That(stack.RemoveOwner(owner), Is.EqualTo(0));
        }

        [Test]
        public void A_timed_entry_ends_on_game_time() {
            var stack = new TimeScaleStack(_clock);
            stack.Push(Owner("hitstop"), 0f, 0.25f);
            _clock.AdvanceFrame();
            _clock.AdvanceFrame();
            Assert.That(stack.TimeScale, Is.EqualTo(0f));
            _clock.AdvanceFrame();
            Assert.That(stack.TimeScale, Is.EqualTo(1f));
            Assert.That(stack.Count, Is.EqualTo(0));
        }

        [Test]
        public void A_timed_entry_does_not_run_down_while_game_time_is_paused() {
            var stack = new TimeScaleStack(_clock);
            stack.Push(Owner("hitstop"), 0.5f, 0.1f);
            _source.FrameDelta = 0f;
            for (var i = 0; i < 10; i++) _clock.AdvanceFrame();
            Assert.That(stack.TimeScale, Is.EqualTo(0.5f));
        }

        [Test]
        public void An_entry_bound_to_an_owner_lifetime_goes_when_it_ends() {
            var stack = new TimeScaleStack(_clock);
            var effect = Lifetime.CreateRoot(LifetimeKind.Transient);
            stack.Push(Owner("field"), 0.5f, effect);
            Assert.That(stack.TimeScale, Is.EqualTo(0.5f));
            effect.End();
            Assert.That(stack.TimeScale, Is.EqualTo(1f));
        }

        [Test]
        public void The_stack_empties_when_the_entity_lifetime_ends() {
            var stack = new TimeScaleStack(_clock);
            var entity = Lifetime.CreateRoot(LifetimeKind.Entity);
            stack.BindTo(entity);
            stack.Push(Owner("a"), 0f);
            entity.End();
            Assert.That(stack.Count, Is.EqualTo(0));
            Assert.That(stack.TimeScale, Is.EqualTo(1f));
        }

        [Test]
        public void Negative_scales_and_durations_are_rejected() {
            var stack = new TimeScaleStack(_clock);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => stack.Push(Owner("a"), -1f));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => stack.Push(Owner("a"), 1f, -1f));
        }

        [Test]
        public void Push_and_pop_allocate_nothing_once_warm() {
            var stack = new TimeScaleStack(_clock);
            var owner = Owner("alloc");
            BBUnity.TestSupport.AllocationAssert.AssertNoAllocations(() => {
                var handle = stack.Push(owner, 0.5f);
                var scale = _clock.DeltaFor(stack);
                stack.Remove(handle);
                if (scale < 0f) Assert.Fail();
            });
        }
    }
}
