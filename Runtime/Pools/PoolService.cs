using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BBUnity.Pools {

    /// <summary>
    /// The one home of pools (<c>Game.Session.Pools</c>), with a session scope and a level scope. A pool is an
    /// <see cref="ObjectPoolReference"/>: this service owns when it is created and when its instances are destroyed, and
    /// the reference still does the spawning. A level-scope pool is tied to a level <see cref="Lifetime"/>: when that ends
    /// the pool's active instances go back to it and it is emptied, unless warm retention keeps it (within a budget of
    /// instances) for the next level that asks for the same prefab under the same name. Session-scope pools live until the
    /// session ends.
    /// <para>
    /// <b>Unload rule:</b> before a scene unloads, <see cref="ReleaseScene"/> returns every pooled instance in it to its
    /// pool and moves it under the pool root, so the next level reuses it instead of the unload destroying it. Anything
    /// that is not pooled is destroyed with the scene. With no root (a plain test) instances are not moved.
    /// </para>
    /// </summary>
    public sealed class PoolService {

        private sealed class Entry {
            public ObjectPoolReference Pool;
            public PoolScope Scope;
        }

        private readonly Lifetime _sessionLifetime;
        private readonly List<Entry> _active = new List<Entry>();
        private readonly List<Entry> _retained = new List<Entry>();

        public PoolService(Lifetime sessionLifetime, Transform root = null) {
            _sessionLifetime = sessionLifetime ?? throw new ArgumentNullException(nameof(sessionLifetime));
            Root = root;
            _sessionLifetime.OnEnd(DestroyEverything);
        }

        /// <summary>
        /// Where pooled instances wait between scenes. It must be in a scene that stays loaded (the session shell); there is
        /// no <c>DontDestroyOnLoad</c>. Null means instances are never moved.
        /// </summary>
        public Transform Root { get; set; }

        /// <summary>Whether level-scope pools survive their level, empty and waiting, for the next level that wants them.</summary>
        public bool WarmRetention { get; set; }

        /// <summary>The most instances warm retention may hold in total; a pool that would go over is destroyed instead.</summary>
        public int WarmRetentionBudget { get; set; } = 64;

        public int PoolCount(PoolScope scope) {
            var count = 0;
            foreach (Entry entry in _active) { if (entry.Scope == scope) { count++; } }
            return count;
        }

        public int RetainedPoolCount => _retained.Count;

        public int RetainedInstanceCount {
            get {
                var count = 0;
                foreach (Entry entry in _retained) { count += entry.Pool.NumberOfInstances; }
                return count;
            }
        }

        public bool Contains(ObjectPoolReference pool) {
            return Find(_active, pool) != null;
        }

        /// <summary>The first live pool with this name, or null.</summary>
        public ObjectPoolReference Find(string name) {
            foreach (Entry entry in _active) { if (entry.Pool.Name == name) { return entry.Pool; } }
            return null;
        }

        /// <summary>
        /// Puts a pool in a scope and fills it to its starting size, and returns the pool to use: the reference given, or a
        /// retained pool of the same name and prefab that a level adopts instead (so its instances are reused). A level-scope
        /// pool needs the level's lifetime and is released when it ends. Registering a pool twice changes nothing.
        /// </summary>
        public ObjectPoolReference Register(PoolScope scope, ObjectPoolReference pool, Lifetime levelLifetime = null) {
            if (pool == null) { throw new ArgumentNullException(nameof(pool)); }
            if (pool.Invalid) { throw new ArgumentException("The pool has no prefab to instantiate.", nameof(pool)); }
            if (scope == PoolScope.Level && levelLifetime == null) { throw new ArgumentException("A level-scope pool needs the level's lifetime.", nameof(levelLifetime)); }
            if (_sessionLifetime.IsEnded) { throw new InvalidOperationException("The session has ended."); }

            Entry existing = Find(_active, pool);
            if (existing != null) { return pool; }

            Entry entry = scope == PoolScope.Level ? TakeRetained(pool) : null;
            if (entry == null) {
                pool.InitializeInstances();
                entry = new Entry { Pool = pool, Scope = scope };
            }
            else {
                entry.Scope = scope;
            }

            _active.Add(entry);
            // Added first: if the level has already ended this runs at once and must find the entry.
            if (scope == PoolScope.Level) { levelLifetime.OnEnd(() => EndLevelPool(entry)); }
            return entry.Pool;
        }

        /// <summary>
        /// Before a scene unloads: returns every pooled instance in it to its pool and moves it under <see cref="Root"/>, so the
        /// unload does not destroy it. Returns how many were moved.
        /// </summary>
        public int ReleaseScene(Scene scene) {
            var moved = 0;
            foreach (Entry entry in _active) { moved += entry.Pool.ReleaseFromScene(scene, Root); }
            foreach (Entry entry in _retained) { moved += entry.Pool.ReleaseFromScene(scene, Root); }
            return moved;
        }

        /// <summary>Destroys every retained pool. A setting that asks for memory back, or a low-memory warning, calls this.</summary>
        public void Trim() {
            foreach (Entry entry in _retained) { entry.Pool.DestroyAll(); }
            _retained.Clear();
        }

        private void EndLevelPool(Entry entry) {
            if (!_active.Remove(entry)) { return; }

            // Active instances go back to the pool and out of the level before anything is destroyed or kept.
            entry.Pool.ClearAll();
            entry.Pool.MoveInstances(Root);

            if (WarmRetention && RetainedInstanceCount + entry.Pool.NumberOfInstances <= WarmRetentionBudget) {
                _retained.Add(entry);
            }
            else {
                entry.Pool.DestroyAll();
            }
        }

        private Entry TakeRetained(ObjectPoolReference wanted) {
            for (var i = 0; i < _retained.Count; i++) {
                ObjectPoolReference pool = _retained[i].Pool;
                if (pool.Name == wanted.Name && pool.Prefab == wanted.Prefab) {
                    Entry entry = _retained[i];
                    _retained.RemoveAt(i);
                    return entry;
                }
            }
            return null;
        }

        private static Entry Find(List<Entry> entries, ObjectPoolReference pool) {
            foreach (Entry entry in entries) { if (entry.Pool == pool) { return entry; } }
            return null;
        }

        private void DestroyEverything() {
            foreach (Entry entry in _active) { entry.Pool.DestroyAll(); }
            foreach (Entry entry in _retained) { entry.Pool.DestroyAll(); }
            _active.Clear();
            _retained.Clear();
        }
    }
}
