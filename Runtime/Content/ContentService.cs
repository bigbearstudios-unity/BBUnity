using System;
using System.Collections.Generic;
using BBUnity.Events;
using UnityEngine;

namespace BBUnity.Content {

    /// <summary>
    /// The one place that loads, counts and releases assets (<c>Game.Content</c>). Every call gives an owner; the asset is
    /// released from the provider when the last owner lets go, and an owner whose lifetime ends releases everything it
    /// holds. Two requests for one asset share one load. The API is the same in every mode: nothing may assume an asset
    /// is loaded unless it holds a completed handle (<see cref="TryGet{T}"/> answers only for assets already loaded).
    /// </summary>
    public sealed class ContentService {

        private readonly IContentProvider _provider;
        private static readonly BBUnity.Diagnostics.LogChannel Channel = new BBUnity.Diagnostics.LogChannel("Content");

        private readonly EventBus _events;
        private readonly BBUnity.Diagnostics.BBLog _log;
        private readonly Dictionary<object, ContentEntry> _entries = new Dictionary<object, ContentEntry>();
        private readonly Dictionary<IContentOwner, List<ContentHandle>> _byOwner = new Dictionary<IContentOwner, List<ContentHandle>>();

        /// <param name="events">The game bus for <see cref="ContentLoadFailed"/>, or null to publish nothing.</param>
        /// <param name="log">Where failed loads are reported, or null for a console log.</param>
        public ContentService(IContentProvider provider, EventBus events = null, BBUnity.Diagnostics.BBLog log = null) {
            _log = log ?? new DiagnosticsService().Log;
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
            _events = events;
        }

        public IContentProvider Provider => _provider;

        /// <summary>How many assets are loaded or loading.</summary>
        public int AssetCount => _entries.Count;

        /// <summary>Makes an owner for something that has no owner type of its own.</summary>
        public ContentOwner CreateOwner(string name, Lifetime lifetime) {
            if (lifetime == null) { throw new ArgumentNullException(nameof(lifetime)); }
            return new ContentOwner(this, name, lifetime);
        }

        /// <summary>
        /// Starts loading the asset for the owner and returns at once. The handle is pending until the provider finishes (a
        /// Direct provider finishes before this returns). An empty reference, or an owner that has already ended, gives a
        /// handle that is failed or released and holds nothing.
        /// </summary>
        public ContentHandle<T> LoadAsync<T>(AssetRef<T> reference, IContentOwner owner) where T : UnityEngine.Object {
            if (owner == null) { throw new ArgumentNullException(nameof(owner)); }

            var address = reference.ToAddress();
            if (!reference.HasValue) { return Inert<T>(address, ContentStatus.Failed, "The reference is empty."); }
            if (owner.Lifetime.IsEnded) { return Inert<T>(address, ContentStatus.Released, null); }

            object key = address.CacheKey;
            bool isNew = !_entries.TryGetValue(key, out ContentEntry entry);
            if (isNew) {
                entry = new ContentEntry(address);
                _entries.Add(key, entry);
            }

            var handle = new ContentHandle<T>(this, entry, owner);
            entry.Handles.Add(handle);
            Track(owner, handle);

            if (isNew) {
                ContentEntry started = entry;
                _provider.Load(address, (asset, error) => Finish(started, asset, error));
            }
            else if (entry.Status != ContentStatus.Pending) {
                handle.Resolve();
            }

            return handle;
        }

        /// <summary>The asset if it is already loaded, for a hot path after a preload. Never loads.</summary>
        public bool TryGet<T>(AssetRef<T> reference, out T asset) where T : UnityEngine.Object {
            asset = null;
            if (!reference.HasValue) { return false; }
            if (!_entries.TryGetValue(reference.ToAddress().CacheKey, out ContentEntry entry)) { return false; }
            if (entry.Status != ContentStatus.Loaded) { return false; }

            asset = entry.Asset as T;
            return asset != null;
        }

        /// <summary>How many owners hold the asset right now.</summary>
        public int ReferenceCount<T>(AssetRef<T> reference) where T : UnityEngine.Object {
            if (!reference.HasValue) { return 0; }
            return _entries.TryGetValue(reference.ToAddress().CacheKey, out ContentEntry entry) ? entry.Handles.Count : 0;
        }

        /// <summary>Loads every asset of the set for the owner. The handle reports progress and completes when all have finished.</summary>
        public PreloadHandle PreloadAsync(PreloadSet set, IContentOwner owner) {
            if (set == null) { throw new ArgumentNullException(nameof(set)); }

            var preload = new PreloadHandle(set.Priority);
            foreach (AssetRef<UnityEngine.Object> asset in set.Assets) {
                if (!asset.HasValue) { continue; }
                preload.Add(LoadAsync(asset, owner));
            }

            preload.Seal();
            return preload;
        }

        /// <summary>Gives back every load the owner holds and cancels the ones still pending.</summary>
        public void ReleaseAll(IContentOwner owner) {
            if (owner == null) { throw new ArgumentNullException(nameof(owner)); }
            if (!_byOwner.TryGetValue(owner, out List<ContentHandle> handles)) { return; }

            _byOwner.Remove(owner);
            foreach (ContentHandle handle in handles.ToArray()) { Release(handle, false); }
        }

        /// <summary>One line per load still held, for the debugger and the leak report.</summary>
        public List<string> DescribeHeldLoads() {
            var lines = new List<string>();
            foreach (ContentEntry entry in _entries.Values) {
                foreach (ContentHandle handle in entry.Handles) {
                    lines.Add(entry.Address + " (" + handle.Status + ") held by " + handle.Owner.Name);
                }
            }
            return lines;
        }

        internal void Release(ContentHandle handle) {
            Release(handle, true);
        }

        private void Release(ContentHandle handle, bool untrack) {
            if (handle.Status == ContentStatus.Released) { return; }

            ContentEntry entry = handle.Entry;
            if (untrack && _byOwner.TryGetValue(handle.Owner, out List<ContentHandle> held)) {
                held.Remove(handle);
                if (held.Count == 0) { _byOwner.Remove(handle.Owner); }
            }

            handle.MarkReleased();
            if (!entry.Handles.Remove(handle) || entry.Handles.Count > 0) { return; }

            // The last user let go. A pending load is released by Finish when the provider reports back.
            if (_entries.TryGetValue(entry.Address.CacheKey, out ContentEntry current) && current == entry) {
                _entries.Remove(entry.Address.CacheKey);
            }
            if (entry.Status == ContentStatus.Loaded) { _provider.Release(entry.Address, entry.Asset); }
        }

        private void Finish(ContentEntry entry, UnityEngine.Object asset, string error) {
            if (entry.Status != ContentStatus.Pending) { return; }

            if (asset == null && string.IsNullOrEmpty(error)) { error = "The provider returned nothing for '" + entry.Address + "'."; }
            bool cancelled = entry.Handles.Count == 0;

            if (cancelled) {
                // Everyone let go while it was loading: give the result straight back.
                entry.Status = asset != null ? ContentStatus.Released : ContentStatus.Failed;
                if (asset != null) { _provider.Release(entry.Address, asset); }
                return;
            }

            if (asset != null) {
                entry.Asset = asset;
                entry.Status = ContentStatus.Loaded;
            }
            else {
                entry.Error = error;
                entry.Status = ContentStatus.Failed;
                // A failed entry is not kept, so the next request tries again.
                if (_entries.TryGetValue(entry.Address.CacheKey, out ContentEntry current) && current == entry) {
                    _entries.Remove(entry.Address.CacheKey);
                }
                _log.Warning(Channel, "could not load '{0}': {1}", entry.Address, error);
                if (_events != null) { _events.Publish(new ContentLoadFailed(entry.Address.ToString(), error)); }
            }

            foreach (ContentHandle handle in entry.Handles.ToArray()) { handle.Resolve(); }
        }

        private void Track(IContentOwner owner, ContentHandle handle) {
            if (!_byOwner.TryGetValue(owner, out List<ContentHandle> held)) {
                held = new List<ContentHandle>();
                _byOwner.Add(owner, held);
                owner.Lifetime.OnEnd(() => ReleaseAll(owner));
            }
            held.Add(handle);
        }

        private ContentHandle<T> Inert<T>(ContentAddress address, ContentStatus status, string error) where T : UnityEngine.Object {
            var entry = new ContentEntry(address) { Status = status == ContentStatus.Failed ? ContentStatus.Failed : ContentStatus.Released, Error = error };
            var handle = new ContentHandle<T>(this, entry, new InertOwner());
            if (status == ContentStatus.Failed) { handle.Resolve(); } else { handle.MarkReleased(); }
            return handle;
        }

        // The owner of a handle that holds nothing. It has no lifetime to end and is never tracked.
        private sealed class InertOwner : IContentOwner {
            public string Name => "(none)";
            public Lifetime Lifetime => null;
        }
    }
}
