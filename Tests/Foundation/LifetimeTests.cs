using System;
using System.Collections.Generic;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BBUnity.Tests {
    public class LifetimeTests {
        sealed class Disposable : IDisposable {
            public int Disposed;
            public void Dispose() => Disposed++;
        }

        [Test]
        public void Children_end_before_their_parent_callbacks_run() {
            var log = new List<string>();
            var session = Lifetime.CreateRoot(LifetimeKind.Session);
            var level = session.CreateChild(LifetimeKind.Level);
            var entity = level.CreateChild(LifetimeKind.Entity);
            session.OnEnd(() => log.Add("session"));
            level.OnEnd(() => log.Add("level"));
            entity.OnEnd(() => log.Add("entity"));

            session.End();

            Assert.That(log, Is.EqualTo(new[] { "entity", "level", "session" }));
            Assert.That(level.IsEnded && entity.IsEnded, Is.True);
        }

        [Test]
        public void Callbacks_run_newest_first() {
            var log = new List<int>();
            var lifetime = Lifetime.CreateRoot(LifetimeKind.Game);
            lifetime.OnEnd(() => log.Add(1));
            lifetime.OnEnd(() => log.Add(2));
            lifetime.End();
            Assert.That(log, Is.EqualTo(new[] { 2, 1 }));
        }

        [Test]
        public void Ending_twice_runs_everything_once() {
            var count = 0;
            var owned = new Disposable();
            var lifetime = Lifetime.CreateRoot(LifetimeKind.Level);
            lifetime.OnEnd(() => count++);
            lifetime.Own(owned);

            lifetime.End();
            lifetime.End();

            Assert.That(count, Is.EqualTo(1));
            Assert.That(owned.Disposed, Is.EqualTo(1));
        }

        [Test]
        public void Ending_a_child_early_leaves_the_parent_running_and_does_not_end_it_again() {
            var count = 0;
            var parent = Lifetime.CreateRoot(LifetimeKind.Level);
            var child = parent.CreateChild(LifetimeKind.Entity);
            child.OnEnd(() => count++);

            child.End();
            parent.End();

            Assert.That(count, Is.EqualTo(1));
            Assert.That(parent.IsEnded, Is.True);
        }

        [Test]
        public void Registration_after_the_end_runs_immediately() {
            var lifetime = Lifetime.CreateRoot(LifetimeKind.Transient);
            lifetime.End();

            var ran = false;
            var owned = new Disposable();
            lifetime.OnEnd(() => ran = true);
            lifetime.Own(owned);

            Assert.That(ran, Is.True);
            Assert.That(owned.Disposed, Is.EqualTo(1));
        }

        [Test]
        public void A_child_of_an_ended_lifetime_starts_ended() {
            var parent = Lifetime.CreateRoot(LifetimeKind.Session);
            parent.End();
            var child = parent.CreateChild(LifetimeKind.Level);
            Assert.That(child.IsEnded, Is.True);
            Assert.That(child.Token.IsCancellationRequested, Is.True);
        }

        [Test]
        public void Token_is_cancelled_by_the_end_and_by_the_parents_end() {
            var session = Lifetime.CreateRoot(LifetimeKind.Session);
            var run = session.CreateChild(LifetimeKind.Level);
            var token = run.Token;
            Assert.That(token.IsCancellationRequested, Is.False);

            session.End();

            Assert.That(token.IsCancellationRequested, Is.True);
            Assert.That(run.Token.IsCancellationRequested, Is.True);
        }

        [Test]
        public void Token_is_cancelled_before_callbacks_run() {
            var lifetime = Lifetime.CreateRoot(LifetimeKind.Level);
            var token = lifetime.Token;
            var cancelledInCallback = false;
            lifetime.OnEnd(() => cancelledInCallback = token.IsCancellationRequested);
            lifetime.End();
            Assert.That(cancelledInCallback, Is.True);
        }

        [Test]
        public void A_throwing_callback_does_not_stop_the_others() {
            var ran = false;
            var lifetime = Lifetime.CreateRoot(LifetimeKind.Level);
            lifetime.OnEnd(() => ran = true);
            lifetime.OnEnd(() => throw new InvalidOperationException("boom"));

            using (var failures = new FailureCapture()) {
                lifetime.End();
                Assert.That(failures.Messages, Has.Some.Match("boom"));
            }

            Assert.That(ran, Is.True);
        }

        [Test]
        public void A_callback_registered_while_ending_runs_at_once() {
            var ran = false;
            var lifetime = Lifetime.CreateRoot(LifetimeKind.Level);
            lifetime.OnEnd(() => lifetime.OnEnd(() => ran = true));
            lifetime.End();
            Assert.That(ran, Is.True);
        }

        [Test]
        public void Null_registrations_are_rejected() {
            var lifetime = Lifetime.CreateRoot(LifetimeKind.Level);
            Assert.Throws<ArgumentNullException>(() => lifetime.OnEnd(null));
            Assert.Throws<ArgumentNullException>(() => lifetime.Own<Disposable>(null));
        }
    }
}
