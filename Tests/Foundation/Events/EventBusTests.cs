using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using BBUnity.TestSupport;

namespace BBUnity.Events.Tests {
    public class EventBusTests {

        private struct Ping : IGameEvent { public int Value; }
        private struct Pong : IGameEvent { public int Value; }

        private EventBus _bus;
        private Lifetime _life;

        [SetUp]
        public void SetUp() {
            _bus = new EventBus();
            _life = Lifetime.CreateRoot(LifetimeKind.Game);
        }

        [Test]
        public void Handlers_receive_the_event_in_subscription_order() {
            var log = new List<string>();
            _bus.Subscribe<Ping>(_life, e => log.Add("a" + e.Value));
            _bus.Subscribe<Ping>(_life, e => log.Add("b" + e.Value));
            _bus.Publish(new Ping { Value = 1 });
            Assert.That(log, Is.EqualTo(new[] { "a1", "b1" }));
        }

        [Test]
        public void A_lower_order_number_runs_first_and_equal_orders_keep_subscription_order() {
            var log = new List<string>();
            _bus.Subscribe<Ping>(_life, e => log.Add("late"), 10);
            _bus.Subscribe<Ping>(_life, e => log.Add("first"), -5);
            _bus.Subscribe<Ping>(_life, e => log.Add("mid1"));
            _bus.Subscribe<Ping>(_life, e => log.Add("mid2"));
            _bus.Publish(new Ping());
            Assert.That(log, Is.EqualTo(new[] { "first", "mid1", "mid2", "late" }));
        }

        [Test]
        public void Only_subscribers_of_that_type_are_called() {
            var pings = 0;
            _bus.Subscribe<Ping>(_life, e => pings++);
            _bus.Publish(new Pong());
            Assert.That(pings, Is.EqualTo(0));
        }

        [Test]
        public void Publishing_with_no_subscribers_is_harmless() {
            Assert.DoesNotThrow(() => _bus.Publish(new Ping()));
        }

        [Test]
        public void An_event_published_during_delivery_runs_after_the_current_one_finishes() {
            var log = new List<string>();
            _bus.Subscribe<Ping>(_life, e => {
                log.Add("ping-start");
                _bus.Publish(new Pong { Value = e.Value });
                log.Add("ping-end");
            });
            _bus.Subscribe<Ping>(_life, e => log.Add("ping-second"));
            _bus.Subscribe<Pong>(_life, e => log.Add("pong"));

            _bus.Publish(new Ping());

            Assert.That(log, Is.EqualTo(new[] { "ping-start", "ping-end", "ping-second", "pong" }));
        }

        [Test]
        public void Queued_events_of_different_types_are_delivered_in_publish_order() {
            var log = new List<string>();
            _bus.Subscribe<Ping>(_life, e => {
                if (e.Value == 0) {
                    _bus.Publish(new Pong());
                    _bus.Publish(new Ping { Value = 1 });
                }
                log.Add("ping" + e.Value);
            });
            _bus.Subscribe<Pong>(_life, e => log.Add("pong"));

            _bus.Publish(new Ping { Value = 0 });

            Assert.That(log, Is.EqualTo(new[] { "ping0", "pong", "ping1" }));
        }

        [Test]
        public void Ending_a_lifetime_unsubscribes_its_handlers() {
            var other = Lifetime.CreateRoot(LifetimeKind.Level);
            var kept = 0;
            var dropped = 0;
            _bus.Subscribe<Ping>(_life, e => kept++);
            _bus.Subscribe<Ping>(other, e => dropped++);

            other.End();
            _bus.Publish(new Ping());

            Assert.That(kept, Is.EqualTo(1));
            Assert.That(dropped, Is.EqualTo(0));
            Assert.That(_bus.SubscriberCount<Ping>(), Is.EqualTo(1));
        }

        [Test]
        public void A_parent_lifetime_ending_removes_a_childs_subscriptions() {
            var session = _life.CreateChild(LifetimeKind.Session);
            var entity = session.CreateChild(LifetimeKind.Entity);
            _bus.Subscribe<Ping>(entity, e => Assert.Fail("should be gone"));
            session.End();
            _bus.Publish(new Ping());
        }

        [Test]
        public void Disposing_a_subscription_removes_it_and_is_harmless_twice() {
            var count = 0;
            var sub = _bus.Subscribe<Ping>(_life, e => count++);
            Assert.That(sub.IsActive, Is.True);
            sub.Dispose();
            sub.Dispose();
            _bus.Publish(new Ping());
            Assert.That(count, Is.EqualTo(0));
            Assert.That(sub.IsActive, Is.False);
            _life.End();
        }

        [Test]
        public void Subscribing_to_an_ended_lifetime_never_delivers() {
            _life.End();
            _bus.Subscribe<Ping>(_life, e => Assert.Fail("ended"));
            _bus.Publish(new Ping());
        }

        [Test]
        public void Subscribing_during_delivery_takes_effect_for_the_next_event() {
            var late = 0;
            var added = false;
            _bus.Subscribe<Ping>(_life, e => {
                if (added) return;
                added = true;
                _bus.Subscribe<Ping>(_life, x => late++);
            });

            _bus.Publish(new Ping());
            Assert.That(late, Is.EqualTo(0));
            _bus.Publish(new Ping());
            Assert.That(late, Is.EqualTo(1));
        }

        [Test]
        public void Unsubscribing_during_delivery_takes_effect_for_the_next_event() {
            var calls = 0;
            Subscription second = default;
            _bus.Subscribe<Ping>(_life, e => second.Dispose());
            second = _bus.Subscribe<Ping>(_life, e => calls++);

            _bus.Publish(new Ping());
            Assert.That(calls, Is.EqualTo(1));
            _bus.Publish(new Ping());
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void A_throwing_handler_is_logged_and_the_rest_still_run() {
            var ran = false;
            _bus.Subscribe<Ping>(_life, e => throw new InvalidOperationException("handler broke"));
            _bus.Subscribe<Ping>(_life, e => ran = true);
            using (var failures = new FailureCapture()) {
                _bus.Publish(new Ping());
                Assert.That(failures.Messages, Has.Some.Match("handler broke"));
            }
            Assert.That(ran, Is.True);
        }

        [Test]
        public void A_throwing_handler_does_not_stop_queued_events_or_later_publishing() {
            var pongs = 0;
            _bus.Subscribe<Ping>(_life, e => {
                _bus.Publish(new Pong());
                throw new InvalidOperationException("handler broke");
            });
            _bus.Subscribe<Pong>(_life, e => pongs++);
            using (var failures = new FailureCapture()) {
                _bus.Publish(new Ping());
                Assert.That(failures.Messages, Has.Some.Match("handler broke"));
            }
            Assert.That(pongs, Is.EqualTo(1));

            _bus.Publish(new Pong());
            Assert.That(pongs, Is.EqualTo(2));
        }

        [Test]
        public void Buses_do_not_share_events() {
            var other = new EventBus();
            var seen = 0;
            other.Subscribe<Ping>(_life, e => seen++);
            _bus.Publish(new Ping());
            Assert.That(seen, Is.EqualTo(0));
        }

        [Test]
        public void Null_arguments_are_rejected() {
            Assert.Throws<ArgumentNullException>(() => _bus.Subscribe<Ping>(null, e => { }));
            Assert.Throws<ArgumentNullException>(() => _bus.Subscribe<Ping>(_life, null));
        }

        [Test]
        public void Publishing_and_queuing_allocate_nothing() {
            var total = 0;
            _bus.Subscribe<Ping>(_life, e => {
                total += e.Value;
                if (e.Value == 1) _bus.Publish(new Pong { Value = 1 });
            });
            _bus.Subscribe<Pong>(_life, e => total += e.Value);
            AllocationAssert.AssertNoAllocations(() => {
                _bus.Publish(new Ping { Value = 1 });
                _bus.Publish(new Ping { Value = 2 });
            });
            Assert.That(total, Is.GreaterThan(0));
        }
    }
}
