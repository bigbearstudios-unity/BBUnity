using System;
using System.Collections.Generic;
using BBUnity.Events;
using BBUnity.Identity;
using NUnit.Framework;

namespace BBUnity.Tests {

    public class GameFacadeTests {

        private GameRoot _saved;
        private GameRoot _root;

        [SetUp]
        public void SetUp() {
            _saved = Game.HasRoot ? Game.Root : null;
            _root = new GameRoot();
            Game.Use(_root);
        }

        [TearDown]
        public void TearDown() {
            _root.Shutdown();
            if (_saved != null) Game.Use(_saved); else Game.Reset();
        }

        private GameSession Start(ulong seed = 42) {
            return _root.StartSession(new ManualClockSource(), seed, 1, 5);
        }

        private struct Probe : IGameEvent { }

        // ---- the root ----

        [Test]
        public void The_facade_forwards_to_the_installed_root() {
            Assert.That(Game.HasRoot, Is.True);
            Assert.That(Game.Root, Is.SameAs(_root));
            Assert.That(Game.Events, Is.SameAs(_root.Events));
            Assert.That(Game.Definitions, Is.SameAs(_root.Definitions));
            Assert.That(Game.Lifetime, Is.SameAs(_root.Lifetime));
            Assert.That(Game.Pause, Is.SameAs(_root.Pause));
            Assert.That(Game.Time, Is.Null);   // a plain test root has no Unity time controller
        }

        [Test]
        public void Without_a_root_the_facade_fails_fast_with_a_message_that_says_why() {
            Game.Reset();
            Assert.That(Game.HasRoot, Is.False);
            Assert.That(Game.HasSession, Is.False);
            var failure = Assert.Throws<InvalidOperationException>(() => { var _ = Game.Events; });
            Assert.That(failure.Message, Does.Contain("no Game root"));
        }

        [Test]
        public void Use_rejects_null_and_Reset_forgets_the_root() {
            Assert.Throws<ArgumentNullException>(() => Game.Use(null));
            Game.Reset();
            Assert.That(Game.HasRoot, Is.False);
        }

        [Test]
        public void The_game_level_services_work_with_no_setup() {
            var seen = 0;
            Game.Events.Subscribe<Probe>(Game.Lifetime, e => seen++);
            Game.Events.Publish(new Probe());
            Assert.That(seen, Is.EqualTo(1));
            Assert.That(Game.Definitions.Count, Is.EqualTo(0));
            Assert.That(Game.Pause.IsPaused, Is.False);
        }

        // ---- the session ----

        [Test]
        public void Session_fails_fast_when_there_is_none_and_the_safe_forms_say_so() {
            Assert.That(Game.HasSession, Is.False);
            GameSession session;
            Assert.That(Game.TryGetSession(out session), Is.False);
            Assert.That(session, Is.Null);
            var failure = Assert.Throws<InvalidOperationException>(() => { var _ = Game.Session; });
            Assert.That(failure.Message, Does.Contain("no play session"));
        }

        [Test]
        public void A_started_session_has_its_services() {
            var session = Start();

            Assert.That(Game.HasSession, Is.True);
            Assert.That(Game.Session, Is.SameAs(session));
            Assert.That(session.Lifetime.Kind, Is.EqualTo(LifetimeKind.Session));
            Assert.That(session.Lifetime.Parent, Is.SameAs(_root.Lifetime));
            Assert.That(session.Clock, Is.Not.Null);
            Assert.That(session.Ticks, Is.Not.Null);
            Assert.That(session.Identities, Is.Not.Null);
            Assert.That(session.Random.WorldSeed, Is.EqualTo(42UL));
            Assert.That(session.Random.SessionCounter, Is.EqualTo(1UL));
        }

        [Test]
        public void The_sessions_clock_ticks_service_and_identities_work_together() {
            var session = Start();
            var id = UniqueId.FromKey("base.thing");
            var model = new Entities.EntityModel(id, null, session.Lifetime, session.Clock, session.Identities);

            session.Ticks.RunFixedTick();

            Assert.That(session.Clock.TickCount, Is.EqualTo(1));
            Assert.That(Game.Session.Identities.Find(id), Is.SameAs(model));
        }

        [Test]
        public void A_sessions_services_are_gone_after_it_ends() {
            var session = Start();
            var id = UniqueId.FromKey("base.thing");
            var model = new Entities.EntityModel(id, null, session.Lifetime, session.Clock, session.Identities);
            var cleaned = false;
            session.Lifetime.OnEnd(() => cleaned = true);

            session.End();

            Assert.That(session.IsEnded, Is.True);
            Assert.That(cleaned, Is.True);
            Assert.That(model.IsAlive, Is.False);
            Assert.That(session.Identities.Count, Is.EqualTo(0));
            Assert.That(Game.HasSession, Is.False);
            Assert.That(IdentityRegistry.Current, Is.Not.SameAs(session.Identities));
            Assert.Throws<InvalidOperationException>(() => session.Register(new object()));
        }

        [Test]
        public void Starting_a_session_makes_its_registry_the_one_scene_components_use_and_ending_clears_it() {
            var session = Start();
            Assert.That(IdentityRegistry.Current, Is.SameAs(session.Identities));
            session.End();
            Assert.That(IdentityRegistry.Current, Is.Null);
        }

        [Test]
        public void There_is_one_session_at_a_time_and_starting_another_ends_the_first() {
            var first = Start(1);
            var second = Start(2);
            Assert.That(first.IsEnded, Is.True);
            Assert.That(second.IsEnded, Is.False);
            Assert.That(Game.Session, Is.SameAs(second));
        }

        [Test]
        public void Ending_a_session_that_is_already_gone_is_harmless() {
            Start();
            _root.EndSession();
            Assert.DoesNotThrow(() => _root.EndSession());
        }

        [Test]
        public void Session_started_and_ended_are_published_on_the_game_bus() {
            var log = new List<string>();
            Game.Events.Subscribe<SessionStarted>(Game.Lifetime, e => log.Add("started"));
            Game.Events.Subscribe<SessionEnded>(Game.Lifetime, e => log.Add("ended"));

            var session = Start();
            Assert.That(log, Is.EqualTo(new[] { "started" }));
            session.End();
            Assert.That(log, Is.EqualTo(new[] { "started", "ended" }));
        }

        [Test]
        public void Shutting_the_game_down_ends_the_session() {
            var session = Start();
            _root.Shutdown();
            Assert.That(session.IsEnded, Is.True);
            Assert.Throws<InvalidOperationException>(() => _root.StartSession(new ManualClockSource(), 1));
        }

        [Test]
        public void Subscriptions_scoped_to_the_session_go_with_it() {
            var session = Start();
            var seen = 0;
            Game.Events.Subscribe<Probe>(session.Lifetime, e => seen++);
            Game.Events.Publish(new Probe());
            session.End();
            Game.Events.Publish(new Probe());
            Assert.That(seen, Is.EqualTo(1));
        }

        [Test]
        public void Pack_services_are_registered_found_and_dropped_with_the_session() {
            var session = Start();
            var service = new List<string>();
            session.Register(service);
            Assert.That(session.Get<List<string>>(), Is.SameAs(service));
            Assert.That(session.Get<Dictionary<string, string>>(), Is.Null);
            session.End();
            Assert.That(session.Get<List<string>>(), Is.Null);
        }

        [Test]
        public void A_session_needs_a_lifetime_and_a_clock_source() {
            Assert.Throws<ArgumentNullException>(() => new GameSession(null, new ManualClockSource(), 1));
            Assert.Throws<ArgumentNullException>(() => new GameSession(_root.Lifetime, null, 1));
        }
    }
}
