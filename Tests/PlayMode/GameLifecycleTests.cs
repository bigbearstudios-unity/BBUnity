using System.Collections;
using BBUnity.GameFlow;
using BBUnity.Identity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BBUnity.Smoke.Tests {

    /// <summary>
    /// The library smoke test for the game and session tiers: boot the game root, start a session through the real shell
    /// component, let it tick, end it, and shut the game down. Nothing may be left over, and nothing may log an error.
    /// </summary>
    public class GameLifecycleTests {

        private sealed class CountingTickable : ITickable {
            public int Ticks;
            public void Tick(in TickInfo info) { Ticks++; }
        }

        private GameRoot _saved;

        [SetUp]
        public void SetUp() {
            _saved = Game.HasRoot ? Game.Root : null;
            Game.Reset();
        }

        [TearDown]
        public void TearDown() {
            Game.Reset();
            if (_saved != null) Game.Use(_saved);
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Boot_play_and_return_to_the_menu_leaves_no_service_behind() {
            // Boot: the host creates the game root and its time controller.
            var bootObject = new GameObject("Boot");
            bootObject.AddComponent<GameHost>();
            Assert.That(Game.HasRoot, Is.True);
            Assert.That(Game.Time, Is.Not.Null);
            Assert.That(Game.HasSession, Is.False);

            // Play: the session shell creates the session and drives its ticks.
            var shellObject = new GameObject("Gameplay");
            // The host's log writes to the console; capture instead so the expected warning does not print.
            var logged = new BBUnity.Diagnostics.RingBufferSink();
            Game.Diagnostics.Log.RemoveSink(Game.Diagnostics.Console);
            Game.Diagnostics.Log.AddSink(logged);
            var shell = shellObject.AddComponent<TestSessionController>();
            Assert.That(logged.Snapshot().ConvertAll(e => e.Message), Has.Some.Match("no Player Prefab"));
            Assert.That(Game.HasSession, Is.True);
            Assert.That(shell.Session, Is.SameAs(Game.Session));

            var session = Game.Session;
            var counter = new CountingTickable();
            session.Ticks.Register(counter, TickPhase.Presentation, TickRate.EveryTick);
            yield return null;
            yield return null;
            Assert.That(counter.Ticks, Is.GreaterThan(0), "the shell drives the session's tick service");
            Assert.That(session.Clock.FrameCount, Is.GreaterThan(0));

            // Pause through the service, as a menu would.
            var pause = Game.Pause.Request(shell, PauseReason.Menu);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            pause.Release();
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            // Return to the menu: the shell goes, and with it the session.
            Object.Destroy(shellObject);
            yield return null;
            Assert.That(session.IsEnded, Is.True);
            Assert.That(Game.HasSession, Is.False);
            Assert.That(IdentityRegistry.Current, Is.Null);
            int ticksAfterEnd = counter.Ticks;
            yield return null;
            Assert.That(counter.Ticks, Is.EqualTo(ticksAfterEnd), "nothing ticks after the session ended");

            // Quit: the host goes, and the game root with it.
            Object.Destroy(bootObject);
            yield return null;
            Assert.That(Game.HasRoot, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }
    }
}
