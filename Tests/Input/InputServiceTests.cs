using System.Collections.Generic;
using BBUnity.GameFlow;
using BBUnity.Identity;
using BBUnity.Statistics.Tests;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Input.Tests {

    /// <summary>The intent map's checks, the player slots, and the input context stack with its pause ownership. No device is involved.</summary>
    public class InputServiceTests : StatisticTestBase {

        private InputContextDefinition Context(string name, bool blocks, bool pauses) {
            var context = Made(ScriptableObject.CreateInstance<InputContextDefinition>());
            context.name = name;
            Set(context, "_blocksBelow", blocks);
            Set(context, "_pausesGame", pauses);
            return context;
        }

        // ---- the map ----

        [Test]
        public void AMapFindsItsTagsByNameAndConfiguresBuffers() {
            var jump = Tag("Jump");
            var map = Made(ScriptableObject.CreateInstance<IntentMapDefinition>());
            map.Add(new IntentBinding("Jump", IntentBindingKind.Button, jump, 0.1f));
            map.Add(new IntentBinding("Movement", IntentBindingKind.Move));

            Assert.AreSame(jump, map.TagNamed("Jump"));
            Assert.IsNull(map.TagNamed("Attack"));

            var intent = new Intent();
            map.Configure(intent);
            intent.Press(jump);
            intent.Latch(0.02f);
            intent.Latch(0.02f);
            Assert.IsTrue(intent.TryConsume(jump), "the map's 0.1 s buffer keeps the press");
        }

        [Test]
        public void AMapReportsItsProblems() {
            var jump = Tag("Jump");
            var map = Made(ScriptableObject.CreateInstance<IntentMapDefinition>());
            map.Add(new IntentBinding("", IntentBindingKind.Button, jump));
            map.Add(new IntentBinding("Jump2", IntentBindingKind.Button, jump));
            map.Add(new IntentBinding("Attack", IntentBindingKind.Button, null));
            map.Add(new IntentBinding("Movement", IntentBindingKind.Move));
            map.Add(new IntentBinding("Look", IntentBindingKind.Move));

            var problems = new List<string>();
            map.Validate(problems);

            Assert.AreEqual(4, problems.Count, string.Join("\n", problems));
        }

        [Test]
        public void AGoodMapHasNoProblems() {
            var map = Made(ScriptableObject.CreateInstance<IntentMapDefinition>());
            map.Add(new IntentBinding("Jump", IntentBindingKind.Button, Tag("Jump")));
            map.Add(new IntentBinding("Movement", IntentBindingKind.Move));

            var problems = new List<string>();
            map.Validate(problems);

            Assert.IsEmpty(problems);
        }

        // ---- slots ----

        [Test]
        public void ASlotBindsAnEntityAndIsFoundBothWays() {
            using (var game = TestGame.Create()) {
                var source = Made(new GameObject("Player")).AddComponent<TestIntentSource>();
                var entity = UniqueId.FromKey("test.entity.player");

                game.Session.Players.Bind(0, source, entity);

                PlayerSlot slot;
                Assert.IsTrue(game.Session.Players.TryGet(0, out slot));
                Assert.AreSame(source, slot.Source);
                Assert.IsTrue(game.Session.Players.IsPlayer(entity));
                Assert.IsFalse(game.Session.Players.IsPlayer(UniqueId.FromKey("test.entity.other")));
            }
        }

        [Test]
        public void ARebindReplacesTheSlotAndAStaleUnbindIsIgnored() {
            using (var game = TestGame.Create()) {
                var first = Made(new GameObject("A")).AddComponent<TestIntentSource>();
                var second = Made(new GameObject("B")).AddComponent<TestIntentSource>();
                var players = game.Session.Players;

                players.Bind(0, first, UniqueId.FromKey("test.entity.a"));
                players.Bind(0, second, UniqueId.FromKey("test.entity.b"));
                Assert.AreEqual(1, players.Count);

                Assert.IsFalse(players.Unbind(0, first), "the first source no longer owns the slot");
                Assert.AreEqual(1, players.Count);
                Assert.IsTrue(players.Unbind(0, second));
                Assert.AreEqual(0, players.Count);
            }
        }

        // ---- contexts ----

        [Test]
        public void GameplayReceivesInputUntilABlockingContextOpens() {
            using (var game = TestGame.Create()) {
                var input = new InputService(game.Root.Pause, game.Root.Events);
                var menu = Context("Menu", blocks: true, pauses: false);

                Assert.IsTrue(input.Receives(null));
                input.Push(menu, this);

                Assert.IsFalse(input.Receives(null));
                Assert.IsTrue(input.Receives(menu));
                Assert.AreEqual(1, input.Version);

                input.Pop(this);
                Assert.IsTrue(input.Receives(null));
                Assert.AreEqual(2, input.Version);
            }
        }

        [Test]
        public void AnOverlayLetsInputThrough() {
            using (var game = TestGame.Create()) {
                var input = new InputService(game.Root.Pause);
                var hud = Context("Hud", blocks: false, pauses: false);

                input.Push(hud, this);

                Assert.IsTrue(input.Receives(null));
                Assert.IsTrue(input.Receives(hud));
            }
        }

        [Test]
        public void AClosingScreenPopsOnlyItsOwnContext() {
            using (var game = TestGame.Create()) {
                var input = new InputService(game.Root.Pause);
                var menu = Context("Menu", true, false);
                var dialogue = Context("Dialogue", true, false);
                var screen = new object();
                var session = new object();

                input.Push(menu, screen);
                input.Push(dialogue, session);
                input.Pop(screen);

                Assert.AreSame(dialogue, input.Top);
                Assert.AreEqual(1, input.Depth);
                Assert.AreEqual(0, input.Pop(screen), "a second pop by the same owner does nothing");
            }
        }

        [Test]
        public void APausingContextPausesThroughPauseServiceAndReleasesOnPop() {
            using (var game = TestGame.Create()) {
                var input = new InputService(game.Root.Pause, game.Root.Events);
                var pause = Context("Pause", true, true);

                input.Push(pause, this);
                Assert.IsTrue(game.Root.Pause.IsPaused);

                input.Pop(this);
                Assert.IsFalse(game.Root.Pause.IsPaused);
            }
        }

        [Test]
        public void AContextChangeIsPublished() {
            using (var game = TestGame.Create()) {
                var input = new InputService(game.Root.Pause, game.Root.Events);
                var menu = Context("Menu", true, false);
                InputContextDefinition seen = null;
                var count = 0;
                game.Root.Events.Subscribe<InputContextChanged>(game.Root.Lifetime, e => { seen = e.Top; count++; });
                input.Push(menu, this);
                input.Pop(this);

                Assert.AreEqual(2, count);
                Assert.IsNull(seen, "popped back to the base context");
            }
        }
    }
}
