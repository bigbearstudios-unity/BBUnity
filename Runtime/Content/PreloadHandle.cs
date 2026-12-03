using System;
using System.Collections.Generic;

namespace BBUnity.Content {

    /// <summary>The loads of one preload set, with progress for the loading screen.</summary>
    public sealed class PreloadHandle {

        private readonly List<ContentHandle> _handles = new List<ContentHandle>();
        private readonly List<Action> _callbacks = new List<Action>();
        private int _finished;
        private bool _sealed;

        internal PreloadHandle(PreloadPriority priority) {
            Priority = priority;
        }

        public PreloadPriority Priority { get; }

        /// <summary>How many loads the set asked for (empty references are skipped).</summary>
        public int Total => _handles.Count;

        /// <summary>How many have finished, loaded or failed.</summary>
        public int Finished => _finished;

        public int Failed { get; private set; }

        /// <summary>0 to 1; an empty set is already 1.</summary>
        public float Progress => Total == 0 ? 1f : (float)_finished / Total;

        public bool IsDone => _sealed && _finished == _handles.Count;

        internal void Add(ContentHandle handle) {
            _handles.Add(handle);
            handle.OnCompleted(() => {
                _finished++;
                if (handle.Status == ContentStatus.Failed) { Failed++; }
                CheckDone();
            });
        }

        // Called once every load of the set has been started, so a Direct provider that finishes at once cannot report done early.
        internal void Seal() {
            _sealed = true;
            CheckDone();
        }

        /// <summary>Runs the callback when every load has finished, or at once if they have.</summary>
        public void OnCompleted(Action callback) {
            if (callback == null) { throw new ArgumentNullException(nameof(callback)); }
            if (IsDone) { callback(); } else { _callbacks.Add(callback); }
        }

        /// <summary>Gives back every load of the set.</summary>
        public void Release() {
            foreach (ContentHandle handle in _handles) { handle.Release(); }
            _callbacks.Clear();
        }

        private void CheckDone() {
            if (!IsDone) { return; }
            var callbacks = _callbacks.ToArray();
            _callbacks.Clear();
            foreach (Action callback in callbacks) { callback(); }
        }
    }
}
