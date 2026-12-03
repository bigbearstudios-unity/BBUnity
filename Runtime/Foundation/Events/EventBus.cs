using System;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Events {

    internal interface IEventChannel {
        bool IsSubscribed(int id);
        void Remove(int id);
        void DeliverNext();
    }

    /// <summary>
    /// The cross-system notification bus (Events.md). Events are structs, delivery is synchronous on the main thread
    /// in subscription order (or by the optional order number), and a handler is tied to a <see cref="Lifetime"/>.
    /// <para>
    /// An event published while another is being delivered is queued and delivered after the current one finishes,
    /// across all event types in publish order, so handlers never recurse. A subscribe or unsubscribe during delivery
    /// takes effect for the next event. Publishing to subscribers, and queuing, allocate nothing once a type's queue
    /// has grown to its working size. A handler that throws is logged and the rest still run.
    /// </para>
    /// <para>
    /// Each bus owns its queues, so two buses (a test and the game) never see each other's events. The design asked
    /// for a static queue per event type; this has the same cost and keeps the "no hidden global state" rule.
    /// </para>
    /// </summary>
    public sealed class EventBus {

        private readonly Dictionary<Type, IEventChannel> _channels = new Dictionary<Type, IEventChannel>();
        private readonly Queue<IEventChannel> _pending = new Queue<IEventChannel>();
        private bool _delivering;

        /// <summary>Delivers the event to its subscribers now, or queues it if another event is being delivered.</summary>
        public void Publish<T>(T gameEvent) where T : struct, IGameEvent {
            var channel = ChannelFor<T>();
            channel.Queue.Enqueue(gameEvent);
            _pending.Enqueue(channel);
            if (_delivering) return;

            _delivering = true;
            try {
                while (_pending.Count > 0) _pending.Dequeue().DeliverNext();
            } finally {
                _delivering = false;
            }
        }

        /// <summary>
        /// Calls <paramref name="handler"/> for every <typeparamref name="T"/> until the lifetime ends. Handlers with a
        /// lower <paramref name="order"/> run first; equal orders run in subscription order.
        /// </summary>
        public Subscription Subscribe<T>(Lifetime lifetime, Action<T> handler, int order = 0) where T : struct, IGameEvent {
            if (lifetime == null) throw new ArgumentNullException(nameof(lifetime));
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            var channel = ChannelFor<T>();
            var id = channel.Add(handler, order);
            lifetime.OnEnd(() => channel.Remove(id));
            return new Subscription(channel, id);
        }

        /// <summary>How many handlers are subscribed to <typeparamref name="T"/>.</summary>
        public int SubscriberCount<T>() where T : struct, IGameEvent {
            IEventChannel channel;
            return _channels.TryGetValue(typeof(T), out channel) ? ((Channel<T>)channel).Count : 0;
        }

        private Channel<T> ChannelFor<T>() where T : struct, IGameEvent {
            IEventChannel channel;
            if (!_channels.TryGetValue(typeof(T), out channel)) {
                channel = new Channel<T>();
                _channels.Add(typeof(T), channel);
            }
            return (Channel<T>)channel;
        }

        private sealed class Channel<T> : IEventChannel where T : struct, IGameEvent {

            private struct Entry {
                public int Id;
                public int Order;
                public Action<T> Handler;
            }

            public readonly Queue<T> Queue = new Queue<T>();

            // Replaced as a whole on every change, so a delivery in progress keeps the list it started with.
            private Entry[] _entries = new Entry[0];
            private int _nextId;

            public int Count => _entries.Length;

            public int Add(Action<T> handler, int order) {
                _nextId++;
                var copy = new Entry[_entries.Length + 1];
                var at = _entries.Length;
                while (at > 0 && _entries[at - 1].Order > order) at--;
                Array.Copy(_entries, 0, copy, 0, at);
                copy[at] = new Entry { Id = _nextId, Order = order, Handler = handler };
                Array.Copy(_entries, at, copy, at + 1, _entries.Length - at);
                _entries = copy;
                return _nextId;
            }

            public bool IsSubscribed(int id) {
                var entries = _entries;
                for (var i = 0; i < entries.Length; i++) {
                    if (entries[i].Id == id) return true;
                }
                return false;
            }

            public void Remove(int id) {
                var at = -1;
                for (var i = 0; i < _entries.Length; i++) {
                    if (_entries[i].Id == id) { at = i; break; }
                }
                if (at < 0) return;
                var copy = new Entry[_entries.Length - 1];
                Array.Copy(_entries, 0, copy, 0, at);
                Array.Copy(_entries, at + 1, copy, at, copy.Length - at);
                _entries = copy;
            }

            public void DeliverNext() {
                var gameEvent = Queue.Dequeue();
                var entries = _entries;
                for (var i = 0; i < entries.Length; i++) {
                    try {
                        entries[i].Handler(gameEvent);
                    } catch (Exception e) {
                        Diagnostics.FailureHook.Exception(e);
                    }
                }
            }
        }
    }
}
