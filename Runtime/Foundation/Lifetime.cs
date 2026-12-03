using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace BBUnity {
    /// <summary>The five lifetimes of Architecture Decisions §3.</summary>
    public enum LifetimeKind {
        Game,
        Session,
        Level,
        Entity,
        Transient,
    }

    /// <summary>
    /// A scope that cleans up what was registered with it when it ends. It gives its owner a cancellation token,
    /// owned disposables and <see cref="OnEnd"/> _callbacks (which is how event subscriptions are scoped).
    /// Ending runs the _children first, then cancels the token, then runs the _callbacks newest first.
    /// Ending twice is harmless, and anything registered after the end runs immediately.
    /// </summary>
    public sealed class Lifetime {
        readonly List<Lifetime> _children = new();
        readonly List<Action> _callbacks = new();
        CancellationTokenSource _tokenSource;

        Lifetime(LifetimeKind kind, Lifetime parent) {
            Kind = kind;
            Parent = parent;
        }

        public LifetimeKind Kind { get; }

        /// <summary>The lifetime this one ends with, or null for a root.</summary>
        public Lifetime Parent { get; }

        public bool IsEnded { get; private set; }

        /// <summary>Cancelled when the lifetime ends. Created on first use; after the end it is already cancelled.</summary>
        public CancellationToken Token {
            get {
                if (IsEnded) return new CancellationToken(true);
                _tokenSource ??= new CancellationTokenSource();
                return _tokenSource.Token;
            }
        }

        /// <summary>Creates a root lifetime (the game lifetime, or one a test owns).</summary>
        public static Lifetime CreateRoot(LifetimeKind kind) => new(kind, null);

        /// <summary>Creates a lifetime that ends with this one. A child of an ended lifetime starts ended.</summary>
        public Lifetime CreateChild(LifetimeKind kind) {
            var child = new Lifetime(kind, this);
            if (IsEnded) child.End();
            else _children.Add(child);
            return child;
        }

        /// <summary>Runs the action when the lifetime ends, or now if it already has.</summary>
        public void OnEnd(Action action) {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (IsEnded) Run(action);
            else _callbacks.Add(action);
        }

        /// <summary>Disposes the object when the lifetime ends, or now if it already has.</summary>
        public T Own<T>(T disposable) where T : IDisposable {
            if (disposable == null) throw new ArgumentNullException(nameof(disposable));
            OnEnd(disposable.Dispose);
            return disposable;
        }

        /// <summary>Ends the lifetime. Does nothing if it has already ended.</summary>
        public void End() => End(true);

        void End(bool detach) {
            if (IsEnded) return;
            IsEnded = true;
            if (detach) Parent?._children.Remove(this);

            for (var i = _children.Count - 1; i >= 0; i--) {
                var child = _children[i];
                _children.RemoveAt(i);
                child.End(false);
            }

            if (_tokenSource != null) {
                var source = _tokenSource;
                _tokenSource = null;
                try { source.Cancel(); }
                catch (Exception e) { Diagnostics.FailureHook.Exception(e); }
                source.Dispose();
            }

            // Callbacks added while these run are executed at once (the lifetime is ended), so a plain loop is enough.
            for (var i = _callbacks.Count - 1; i >= 0; i--) Run(_callbacks[i]);
            _callbacks.Clear();
        }

        static void Run(Action action) {
            try { action(); }
            catch (Exception e) { Diagnostics.FailureHook.Exception(e); }
        }
    }
}
