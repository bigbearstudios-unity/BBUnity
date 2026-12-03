using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace BBUnity.Content {

    /// <summary>
    /// One owner's hold on one asset. It is pending until the provider finishes, then loaded or failed, and released when
    /// the owner lets go. Give it back with <see cref="Release"/> (or release everything of the owner at once).
    /// </summary>
    public class ContentHandle {

        private readonly ContentService _service;
        private readonly Type _expected;
        private List<Action> _callbacks;

        internal ContentHandle(ContentService service, ContentEntry entry, IContentOwner owner, Type expected) {
            _service = service;
            Entry = entry;
            Owner = owner;
            _expected = expected;
        }

        internal ContentEntry Entry { get; }

        public IContentOwner Owner { get; }

        public ContentStatus Status { get; private set; } = ContentStatus.Pending;

        /// <summary>Why the load failed, or null.</summary>
        public string Error { get; private set; }

        public bool IsDone => Status != ContentStatus.Pending;

        /// <summary>The loaded asset, or null while pending, after a failure and after release.</summary>
        public UnityEngine.Object UntypedAsset => Status == ContentStatus.Loaded ? Entry.Asset : null;

        /// <summary>Runs the callback when the load finishes (loaded or failed), or at once if it already has. A released handle never calls it.</summary>
        public void OnCompleted(Action callback) {
            if (callback == null) { throw new ArgumentNullException(nameof(callback)); }

            if (Status == ContentStatus.Pending) {
                (_callbacks ??= new List<Action>()).Add(callback);
            }
            else if (Status != ContentStatus.Released) {
                callback();
            }
        }

        /// <summary>Gives this hold back. The asset is released from the provider when it was the last one. Harmless twice.</summary>
        public void Release() {
            _service.Release(this);
        }

        // Called by the service once the entry has finished.
        internal void Resolve() {
            if (Status != ContentStatus.Pending) { return; }

            if (Entry.Status == ContentStatus.Failed) {
                Fail(Entry.Error);
            }
            else if (!_expected.IsInstanceOfType(Entry.Asset)) {
                Fail("'" + Entry.Address + "' is a " + Entry.Asset.GetType().Name + ", not a " + _expected.Name + ".");
            }
            else {
                Status = ContentStatus.Loaded;
            }

            RunCallbacks();
        }

        internal void MarkReleased() {
            Status = ContentStatus.Released;
            _callbacks = null;
        }

        private void Fail(string error) {
            Status = ContentStatus.Failed;
            Error = error;
        }

        private void RunCallbacks() {
            List<Action> callbacks = _callbacks;
            _callbacks = null;
            if (callbacks == null) { return; }

            foreach (Action callback in callbacks) { callback(); }
        }
    }

    /// <summary>A <see cref="ContentHandle"/> for an asset of a known type. It can be awaited.</summary>
    public sealed class ContentHandle<T> : ContentHandle where T : UnityEngine.Object {

        internal ContentHandle(ContentService service, ContentEntry entry, IContentOwner owner) : base(service, entry, owner, typeof(T)) { }

        /// <summary>The loaded asset, or null while pending, after a failure and after release.</summary>
        public T Asset => UntypedAsset as T;

        public ContentHandle<T> OnCompleted(Action<ContentHandle<T>> callback) {
            if (callback == null) { throw new ArgumentNullException(nameof(callback)); }
            OnCompleted(() => callback(this));
            return this;
        }

        public Awaiter GetAwaiter() {
            return new Awaiter(this);
        }

        public readonly struct Awaiter : INotifyCompletion {

            private readonly ContentHandle<T> _handle;

            internal Awaiter(ContentHandle<T> handle) {
                _handle = handle;
            }

            public bool IsCompleted => _handle.IsDone;

            public void OnCompleted(Action continuation) {
                _handle.OnCompleted(continuation);
            }

            public T GetResult() {
                return _handle.Asset;
            }
        }
    }
}
