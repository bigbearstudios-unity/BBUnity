using System.Collections.Generic;
using System.Text;
using BBUnity.Statistics.Tests;
using BBUnity.Tags;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Input.Tests {

    /// <summary>
    /// Intents: latching into the fixed tick, buffering and consuming a press, the sources (a test source, a replay), and no allocation per tick. All on
    /// intent tags made in the test and a fake clock; no device is involved.
    /// </summary>
    public class IntentTests : StatisticTestBase {

        private TagDefinition _jump;
        private TagDefinition _attack;
        private Intent _intent;

        [SetUp]
        public void SetUp() {
            _jump = Tag("Jump");
            _attack = Tag("Attack");
            _intent = new Intent();
        }

        [Test]
        public void APressIsInvisibleUntilTheTickLatchesIt() {
            _intent.Press(_jump);
            _intent.SetMove(new Vector2(1f, 0f));

            Assert.IsFalse(_intent.Pressed(_jump));
            Assert.IsFalse(_intent.Held(_jump));
            Assert.AreEqual(Vector2.zero, _intent.Move);

            _intent.Latch(0.02f);

            Assert.IsTrue(_intent.Pressed(_jump));
            Assert.IsTrue(_intent.Held(_jump));
            Assert.AreEqual(new Vector2(1f, 0f), _intent.Move);
        }

        [Test]
        public void PressedLastsOneTickAndHeldLastsUntilRelease() {
            _intent.Press(_jump);
            _intent.Latch(0.02f);
            _intent.Latch(0.02f);

            Assert.IsFalse(_intent.Pressed(_jump));
            Assert.IsTrue(_intent.Held(_jump));

            _intent.Release(_jump);
            _intent.Latch(0.02f);

            Assert.IsTrue(_intent.Released(_jump));
            Assert.IsFalse(_intent.Held(_jump));

            _intent.Latch(0.02f);
            Assert.IsFalse(_intent.Released(_jump));
        }

        [Test]
        public void ATapBetweenTwoTicksIsNotLost() {
            _intent.Press(_jump);
            _intent.Release(_jump);
            _intent.Latch(0.02f);

            Assert.IsTrue(_intent.Pressed(_jump));
            Assert.IsTrue(_intent.Released(_jump));
            Assert.IsFalse(_intent.Held(_jump));
            Assert.IsTrue(_intent.TryConsume(_jump));
        }

        [Test]
        public void APressIsConsumedOnce() {
            _intent.Press(_jump);
            _intent.Latch(0.02f);

            Assert.IsTrue(_intent.TryConsume(_jump));
            Assert.IsFalse(_intent.TryConsume(_jump), "a second system must not get the same press");
            Assert.IsTrue(_intent.Pressed(_jump), "reading Pressed does not consume");
        }

        [Test]
        public void ANewPressCanBeConsumedAgain() {
            _intent.Press(_jump);
            _intent.Latch(0.02f);
            Assert.IsTrue(_intent.TryConsume(_jump));

            _intent.Release(_jump);
            _intent.Latch(0.02f);
            _intent.Press(_jump);
            _intent.Latch(0.02f);

            Assert.IsTrue(_intent.TryConsume(_jump));
        }

        [Test]
        public void WithoutABufferAPressIsAvailableOnlyInItsOwnTick() {
            _intent.Press(_jump);
            _intent.Latch(0.02f);
            _intent.Latch(0.02f);

            Assert.IsFalse(_intent.TryConsume(_jump));
        }

        [Test]
        public void ABufferedPressSurvivesItsWindowAndIsConsumedOnce() {
            _intent.SetBuffer(_jump, 0.1f);
            _intent.Press(_jump);
            _intent.Release(_jump);
            _intent.Latch(0.02f);

            // Four more ticks: 0.08 s of the 0.1 s window gone.
            for (var i = 0; i < 4; i++) {
                _intent.Latch(0.02f);
                Assert.IsTrue(_intent.IsAvailable(_jump), "tick " + i);
            }

            Assert.IsTrue(_intent.TryConsume(_jump), "a landing state reads the buffered jump");
            Assert.IsFalse(_intent.TryConsume(_jump));
        }

        [Test]
        public void ABufferedPressExpires() {
            _intent.SetBuffer(_jump, 0.1f);
            _intent.Press(_jump);
            _intent.Latch(0.02f);
            for (var i = 0; i < 5; i++) _intent.Latch(0.02f);

            Assert.IsFalse(_intent.TryConsume(_jump));
        }

        [Test]
        public void TheBufferFreezesWhenGameTimeStops() {
            _intent.SetBuffer(_jump, 0.1f);
            _intent.Press(_jump);
            _intent.Latch(0.02f);
            // Hit stop or a pause: the source passes the entity's own delta, which is 0.
            for (var i = 0; i < 50; i++) _intent.Latch(0f);

            Assert.IsTrue(_intent.TryConsume(_jump));
        }

        [Test]
        public void TagsAreIndependent() {
            _intent.Press(_jump);
            _intent.Press(_attack);
            _intent.Latch(0.02f);

            Assert.IsTrue(_intent.TryConsume(_jump));
            Assert.IsTrue(_intent.TryConsume(_attack));
        }

        [Test]
        public void ClearReleasesWhatIsHeldAndDropsTheMove() {
            _intent.Press(_jump);
            _intent.SetMove(Vector2.right);
            _intent.Latch(0.02f);

            _intent.Clear();
            _intent.Latch(0.02f);

            Assert.IsTrue(_intent.Released(_jump));
            Assert.IsFalse(_intent.Held(_jump));
            Assert.AreEqual(Vector2.zero, _intent.Move);
            Assert.IsFalse(_intent.TryConsume(_jump));
        }

        [Test]
        public void AimIsOptional() {
            _intent.SetAim(new Vector2(0f, 1f));
            _intent.Latch(0.02f);
            Assert.IsTrue(_intent.HasAim);
            Assert.AreEqual(new Vector2(0f, 1f), _intent.Aim);

            _intent.ClearAim();
            _intent.Latch(0.02f);
            Assert.IsFalse(_intent.HasAim);
        }

        [Test]
        public void LatchingAllocatesNothing() {
            _intent.SetBuffer(_jump, 0.1f);
            _intent.Press(_jump);
            _intent.Press(_attack);
            _intent.Latch(0.02f);

            AllocationAssert.AssertNoAllocations(() => {
                _intent.SetMove(Vector2.right);
                _intent.Press(_jump);
                _intent.Release(_jump);
                _intent.Latch(0.02f);
                _intent.TryConsume(_jump);
                _intent.Pressed(_attack);
            });
        }

        // ---- sources ----

        [Test]
        public void ATestSourceLatchesOnTheFixedTick() {
            using (var game = TestGame.Create()) {
                var host = Made(new GameObject("Source"));
                var source = host.AddComponent<TestIntentSource>();

                source.Press(_jump).MoveTo(1f);
                Assert.IsFalse(source.Current.Pressed(_jump), "written, not yet latched");

                game.Tick();

                Assert.IsTrue(source.Current.Pressed(_jump));
                Assert.AreEqual(1f, source.Current.Move.x);
            }
        }

        [Test]
        public void ABufferedPressSurvivesUntilItsFixedTickAndIsConsumedOnce() {
            using (var game = TestGame.Create()) {
                var host = Made(new GameObject("Source"));
                var source = host.AddComponent<TestIntentSource>();
                source.Current.SetBuffer(_jump, 0.1f);

                source.Press(_jump).Release(_jump);
                game.Tick();
                game.Tick(2);

                Assert.IsTrue(source.Current.TryConsume(_jump));
                Assert.IsFalse(source.Current.TryConsume(_jump));
            }
        }

        [Test]
        public void ADisabledSourceDropsItsInput() {
            using (var game = TestGame.Create()) {
                var host = Made(new GameObject("Source"));
                var source = host.AddComponent<TestIntentSource>();
                source.Press(_jump).MoveTo(1f);
                game.Tick();

                source.enabled = false;
                source.enabled = true;
                game.Tick();

                Assert.IsFalse(source.Current.Held(_jump));
                Assert.AreEqual(Vector2.zero, source.Current.Move);
            }
        }

        [Test]
        public void AReplayReproducesTheRecordedStream() {
            using (var game = TestGame.Create()) {
                var recording = new IntentRecording();
                var live = Made(new GameObject("Live")).AddComponent<TestIntentSource>();

                // A scripted run: walk, jump, a quick attack tap, release the jump, stop.
                for (var tick = 0; tick < 12; tick++) {
                    if (tick == 0) live.MoveTo(1f);
                    if (tick == 2) live.Press(_jump);
                    if (tick == 4) live.Press(_attack).Release(_attack);
                    if (tick == 7) live.Release(_jump);
                    if (tick == 9) live.MoveTo(0f);
                    live.Step();
                    recording.Capture(live.Current);
                }

                var replay = Made(new GameObject("Replay")).AddComponent<ReplayIntentSource>();
                replay.Play(recording);

                for (var tick = 0; tick < 12; tick++) {
                    replay.LatchNow(0.02f);
                    Assert.AreEqual(Describe(recording.Frames[tick]), Describe(replay.Current), "tick " + tick);
                }

                replay.LatchNow(0.02f);
                Assert.IsFalse(replay.IsPlaying);
                Assert.AreEqual(Vector2.zero, replay.Current.Move, "quiet after the last frame");
                Assert.IsFalse(replay.Current.Held(_jump));
            }
        }

        private static string Describe(IntentFrame frame) {
            var text = new StringBuilder();
            text.Append("move=").Append(frame.Move).Append(" ");
            Append(text, "pressed", frame.Pressed);
            Append(text, "held", frame.Held);
            Append(text, "released", frame.Released);
            return text.ToString();
        }

        private static string Describe(Intent intent) {
            var frame = new IntentFrame { Move = intent.Move };
            intent.CollectPressed(frame.Pressed);
            intent.CollectHeld(frame.Held);
            intent.CollectReleased(frame.Released);
            return Describe(frame);
        }

        private static void Append(StringBuilder text, string label, List<TagDefinition> tags) {
            text.Append(label).Append("=[");
            for (var i = 0; i < tags.Count; i++) text.Append(tags[i].name).Append(',');
            text.Append("] ");
        }
    }
}
