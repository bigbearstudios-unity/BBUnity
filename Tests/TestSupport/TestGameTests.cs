using System;
using BBUnity.Events;
using BBUnity.Identity;
using BBUnity.TestSupport;
using NUnit.Framework;

namespace BBUnity.Tests {

    public class TestGameTests {

        private struct Ping : IGameEvent { }

        [Test]
        public void One_line_gives_a_game_and_a_session() {
            using (var game = TestGame.Create()) {
                Assert.That(Game.HasRoot, Is.True);
                Assert.That(Game.HasSession, Is.True);
                Assert.That(Game.Session, Is.SameAs(game.Session));
                Assert.That(game.Session.Random.WorldSeed, Is.EqualTo(TestGame.DefaultSeed));
            }
        }

        [Test]
        public void Disposing_ends_the_session_the_game_and_restores_the_previous_root() {
            var before = Game.HasRoot ? Game.Root : null;
            GameSession session;
            Lifetime gameLifetime;
            using (var game = TestGame.Create()) {
                session = game.Session;
                gameLifetime = game.Root.Lifetime;
            }
            Assert.That(session.IsEnded, Is.True);
            Assert.That(gameLifetime.IsEnded, Is.True);
            Assert.That(IdentityRegistry.Current, Is.Null);
            if (before != null) Assert.That(Game.Root, Is.SameAs(before));
            else Assert.That(Game.HasRoot, Is.False);
        }

        [Test]
        public void Nested_games_restore_the_outer_one() {
            using (var outer = TestGame.Create()) {
                using (var inner = TestGame.Create(seed: 7)) {
                    Assert.That(Game.Root, Is.SameAs(inner.Root));
                }
                Assert.That(Game.Root, Is.SameAs(outer.Root));
                Assert.That(outer.Session.IsEnded, Is.False);
            }
        }

        [Test]
        public void Disposing_twice_is_harmless() {
            var game = TestGame.Create();
            game.Dispose();
            Assert.DoesNotThrow(() => game.Dispose());
        }

        [Test]
        public void The_fixed_seed_makes_random_results_repeat() {
            ulong first, second;
            using (var game = TestGame.Create()) first = game.Session.Random.Stream("Combat").NextULong();
            using (var game = TestGame.Create()) second = game.Session.Random.Stream("Combat").NextULong();
            Assert.That(second, Is.EqualTo(first));

            using (var game = TestGame.Create(seed: 99)) Assert.That(game.Session.Random.Stream("Combat").NextULong(), Is.Not.EqualTo(first));
        }

        [Test]
        public void Time_moves_only_when_the_test_says_so() {
            using (var game = TestGame.Create(fixedDelta: 0.5f, frameDelta: 0.25f)) {
                Assert.That(game.Session.Clock.TickCount, Is.EqualTo(0));
                game.Tick(3);
                game.Frame(2);
                Assert.That(game.Session.Clock.TickCount, Is.EqualTo(3));
                Assert.That(game.Session.Clock.FrameCount, Is.EqualTo(2));
                Assert.That(game.Session.Clock.GameTime, Is.EqualTo(0.5).Within(1e-6));
            }
        }

        [Test]
        public void Advance_runs_enough_ticks_to_cover_the_seconds() {
            using (var game = TestGame.Create(fixedDelta: 0.1f, frameDelta: 0.1f)) {
                game.Advance(1f);
                Assert.That(game.Session.Clock.TickCount, Is.EqualTo(10));
                Assert.That(game.Session.Clock.GameTime, Is.EqualTo(1.0).Within(1e-5));
            }
        }

        [Test]
        public void A_zero_frame_delta_simulates_a_pause() {
            using (var game = TestGame.Create()) {
                game.ClockSource.FrameDelta = 0f;
                game.Frame(10);
                Assert.That(game.Session.Clock.GameTime, Is.EqualTo(0.0));
            }
        }

        [Test]
        public void The_game_can_be_created_with_no_session_for_a_menu_test() {
            using (var game = TestGame.Create(startSession: false)) {
                Assert.That(game.Session, Is.Null);
                Assert.That(Game.HasSession, Is.False);
                var started = game.Root.StartSession(game.ClockSource, 1);
                Assert.That(Game.Session, Is.SameAs(started));
            }
        }

        [Test]
        public void Everything_a_test_registers_through_the_facade_goes_with_the_game() {
            var seen = 0;
            using (var game = TestGame.Create()) {
                Game.Events.Subscribe<Ping>(Game.Lifetime, e => seen++);
                Game.Events.Publish(new Ping());
                var model = new Entities.EntityModel(UniqueId.FromKey("base.x"), null, game.Session.Lifetime, game.Session.Clock, game.Session.Identities);
                Assert.That(Game.Session.Identities.Find(model.Id), Is.SameAs(model));
            }
            Assert.That(seen, Is.EqualTo(1));
            Assert.That(Game.HasSession, Is.False);
        }
    }
}
