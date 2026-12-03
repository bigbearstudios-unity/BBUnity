using System;
using System.Collections.Generic;
using BBUnity.Controllers;
using BBUnity.Events;

namespace BBUnity.GameFlow {

    /// <summary>Why something asked for a pause.</summary>
    public enum PauseReason {
        Menu,
        Overlay,
        Focus,
        Device,
        Debug,
        Cutscene,
    }

    /// <summary>Published when the game goes from running to paused, or back.</summary>
    public readonly struct PauseChanged : IGameEvent {
        public PauseChanged(bool paused) { Paused = paused; }
        public bool Paused { get; }
    }

    /// <summary>One pause request. Release it when the owner no longer needs the pause.</summary>
    public readonly struct PauseRequest {

        private readonly PauseService _service;
        private readonly int _id;

        internal PauseRequest(PauseService service, int id) {
            _service = service;
            _id = id;
        }

        public bool IsActive => _service != null && _service.IsActive(_id);

        public void Release() {
            if (_service != null) _service.Release(_id);
        }
    }

    /// <summary>
    /// The only owner of pause requests (Game Flow.md). Each request has an owner and a reason, and the game is paused while
    /// any request exists: the service holds the time controller's pause, which beats every time modifier, so a hit stop
    /// never releases a pause. Owners release their own requests, and an owner that disappears releases automatically: a
    /// <see cref="Lifetime"/> owner when it ends, a Unity object when it is destroyed (found by <see cref="Update"/>, which the
    /// game host calls each frame). Publishes <see cref="PauseChanged"/> when the paused state changes. Not thread safe.
    /// </summary>
    public sealed class PauseService {

        private struct Entry {
            public int Id;
            public object Owner;
            public PauseReason Reason;
        }

        private readonly TimeController _time;
        private readonly EventBus _events;
        private readonly List<Entry> _requests = new List<Entry>();
        private int _nextId = 1;

        public PauseService(TimeController time, EventBus events = null) {
            _time = time;
            _events = events;
        }

        public bool IsPaused => _requests.Count > 0;

        public int RequestCount => _requests.Count;

        /// <summary>True if any request has this reason.</summary>
        public bool IsPausedFor(PauseReason reason) {
            for (var i = 0; i < _requests.Count; i++) {
                if (_requests[i].Reason == reason) return true;
            }
            return false;
        }

        /// <summary>Pauses the game for <paramref name="owner"/>. The owner releases it, or goes away.</summary>
        public PauseRequest Request(object owner, PauseReason reason) {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            var wasPaused = IsPaused;
            var id = _nextId++;
            _requests.Add(new Entry { Id = id, Owner = owner, Reason = reason });
            if (!wasPaused) SetPaused(true);
            return new PauseRequest(this, id);
        }

        /// <summary>Pauses the game until the lifetime ends, or the request is released earlier.</summary>
        public PauseRequest Request(Lifetime owner, PauseReason reason) {
            var request = Request((object)owner, reason);
            owner.OnEnd(request.Release);
            return request;
        }

        /// <summary>Releases every request the owner made. Returns how many.</summary>
        public int ReleaseAll(object owner) {
            var released = 0;
            for (var i = _requests.Count - 1; i >= 0; i--) {
                if (!ReferenceEquals(_requests[i].Owner, owner)) continue;
                _requests.RemoveAt(i);
                released++;
            }
            if (released > 0 && _requests.Count == 0) SetPaused(false);
            return released;
        }

        /// <summary>Releases the requests whose owner has disappeared (a destroyed Unity object).</summary>
        public void Update() {
            if (_requests.Count == 0) return;
            var removed = false;
            for (var i = _requests.Count - 1; i >= 0; i--) {
                if (!IsGone(_requests[i].Owner)) continue;
                _requests.RemoveAt(i);
                removed = true;
            }
            if (removed && _requests.Count == 0) SetPaused(false);
        }

        internal bool IsActive(int id) {
            for (var i = 0; i < _requests.Count; i++) {
                if (_requests[i].Id == id) return true;
            }
            return false;
        }

        internal void Release(int id) {
            for (var i = 0; i < _requests.Count; i++) {
                if (_requests[i].Id != id) continue;
                _requests.RemoveAt(i);
                if (_requests.Count == 0) SetPaused(false);
                return;
            }
        }

        private static bool IsGone(object owner) {
            var unityObject = owner as UnityEngine.Object;
            if (!ReferenceEquals(unityObject, null)) return unityObject == null;
            var lifetime = owner as Lifetime;
            return lifetime != null && lifetime.IsEnded;
        }

        private void SetPaused(bool paused) {
            if (_time != null) _time.Paused = paused;
            if (_events != null) _events.Publish(new PauseChanged(paused));
        }
    }
}
