using System;
using System.Collections;
using System.Reflection;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BBUnity.Pools.Tests {

    public class PoolServiceTests {

        private Lifetime _session;
        private Transform _root;
        private PoolService _service;
        private GameObject _prefab;

        [SetUp]
        public void SetUp() {
            _session = Lifetime.CreateRoot(LifetimeKind.Session);
            _root = TestUtilities.CreateGameObject(name: "Pool Root").transform;
            _service = new PoolService(_session, _root);
            _prefab = TestUtilities.CreateGameObject(name: "Pooled Prefab Stand-in");
        }

        [TearDown]
        public void TearDown() {
            _session.End();
            TestUtilities.DestroyRootObjectsInScene();
        }

        private ObjectPoolReference NewPool(string name = "Effect", int startingSize = 2) {
            return new ObjectPoolReference(name, _prefab, startingSize, 10);
        }

        // ---- registering ----

        [Test]
        public void Registering_fills_the_pool_and_counts_it_in_its_scope() {
            var pool = NewPool();

            ObjectPoolReference used = _service.Register(PoolScope.Session, pool);

            Assert.That(used, Is.SameAs(pool));
            Assert.That(pool.NumberOfInstances, Is.EqualTo(2));
            Assert.That(_service.PoolCount(PoolScope.Session), Is.EqualTo(1));
            Assert.That(_service.PoolCount(PoolScope.Level), Is.EqualTo(0));
            Assert.That(_service.Find("Effect"), Is.SameAs(pool));
            Assert.That(_service.Contains(pool), Is.True);
        }

        [Test]
        public void Registering_a_pool_twice_changes_nothing() {
            var pool = NewPool();
            _service.Register(PoolScope.Session, pool);

            _service.Register(PoolScope.Session, pool);

            Assert.That(_service.PoolCount(PoolScope.Session), Is.EqualTo(1));
            Assert.That(pool.NumberOfInstances, Is.EqualTo(2));
        }

        [Test]
        public void A_level_pool_needs_a_lifetime_and_an_invalid_pool_is_refused() {
            Assert.Throws<ArgumentException>(() => _service.Register(PoolScope.Level, NewPool()));
            Assert.Throws<ArgumentException>(() => _service.Register(PoolScope.Session, new ObjectPoolReference("None", null)));
        }

        // ---- scope retention ----

        [Test]
        public void A_level_pool_is_emptied_when_its_level_ends_and_a_session_pool_is_untouched() {
            var level = Lifetime.CreateRoot(LifetimeKind.Level);
            var shared = NewPool("Shared");
            var local = NewPool("Local");
            _service.Register(PoolScope.Session, shared);
            _service.Register(PoolScope.Level, local, level);

            level.End();

            Assert.That(_service.PoolCount(PoolScope.Level), Is.EqualTo(0));
            Assert.That(local.NumberOfInstances, Is.EqualTo(0));
            Assert.That(_service.PoolCount(PoolScope.Session), Is.EqualTo(1));
            Assert.That(shared.NumberOfInstances, Is.EqualTo(2));
        }

        [Test]
        public void Ending_a_level_returns_its_active_instances_first()
        {
            _service.WarmRetention = true;
            var level = Lifetime.CreateRoot(LifetimeKind.Level);
            var pool = NewPool();
            _service.Register(PoolScope.Level, pool, level);
            PoolBehavior spawned = pool.Spawn();
            Assert.That(spawned.gameObject.activeSelf, Is.True);

            level.End();

            Assert.That(spawned.gameObject.activeSelf, Is.False);
            Assert.That(spawned.transform.parent, Is.SameAs(_root));
        }

        [Test]
        public void Warm_retention_keeps_a_level_pool_for_the_next_level_that_asks_for_the_same_prefab() {
            _service.WarmRetention = true;
            var first = Lifetime.CreateRoot(LifetimeKind.Level);
            var pool = NewPool();
            _service.Register(PoolScope.Level, pool, first);
            first.End();

            Assert.That(_service.RetainedPoolCount, Is.EqualTo(1));
            Assert.That(_service.RetainedInstanceCount, Is.EqualTo(2));
            Assert.That(_service.PoolCount(PoolScope.Level), Is.EqualTo(0));

            var second = Lifetime.CreateRoot(LifetimeKind.Level);
            ObjectPoolReference used = _service.Register(PoolScope.Level, NewPool(), second);

            Assert.That(used, Is.SameAs(pool), "the retained pool is reused, not a new one");
            Assert.That(used.NumberOfInstances, Is.EqualTo(2));
            Assert.That(_service.RetainedPoolCount, Is.EqualTo(0));
            Assert.That(_service.PoolCount(PoolScope.Level), Is.EqualTo(1));
        }

        [Test]
        public void A_retained_pool_is_not_reused_for_another_prefab() {
            _service.WarmRetention = true;
            var first = Lifetime.CreateRoot(LifetimeKind.Level);
            _service.Register(PoolScope.Level, NewPool(), first);
            first.End();

            var other = TestUtilities.CreateGameObject(name: "Other Prefab");
            var wanted = new ObjectPoolReference("Effect", other, 1, 10);
            ObjectPoolReference used = _service.Register(PoolScope.Level, wanted, Lifetime.CreateRoot(LifetimeKind.Level));

            Assert.That(used, Is.SameAs(wanted));
            Assert.That(_service.RetainedPoolCount, Is.EqualTo(1));
        }

        [Test]
        public void A_pool_over_the_retention_budget_is_destroyed_and_Trim_empties_the_rest() {
            _service.WarmRetention = true;
            _service.WarmRetentionBudget = 3;
            var level = Lifetime.CreateRoot(LifetimeKind.Level);
            var fits = NewPool("Fits", 2);
            var tooMany = NewPool("TooMany", 2);
            _service.Register(PoolScope.Level, fits, level);
            _service.Register(PoolScope.Level, tooMany, level);

            level.End();

            Assert.That(_service.RetainedPoolCount, Is.EqualTo(1));
            // Which of the two is kept is not promised: one is, and the other is emptied.
            Assert.That(fits.NumberOfInstances + tooMany.NumberOfInstances, Is.EqualTo(2));
            Assert.That(_service.RetainedInstanceCount, Is.EqualTo(2));

            _service.Trim();

            Assert.That(_service.RetainedPoolCount, Is.EqualTo(0));
            Assert.That(fits.NumberOfInstances, Is.EqualTo(0));
        }

        [Test]
        public void Without_warm_retention_nothing_is_kept() {
            var level = Lifetime.CreateRoot(LifetimeKind.Level);
            _service.Register(PoolScope.Level, NewPool(), level);

            level.End();

            Assert.That(_service.RetainedPoolCount, Is.EqualTo(0));
        }

        [Test]
        public void Ending_the_session_destroys_every_pool_including_retained_ones() {
            _service.WarmRetention = true;
            var level = Lifetime.CreateRoot(LifetimeKind.Level);
            var retained = NewPool("Retained");
            var shared = NewPool("Shared");
            _service.Register(PoolScope.Level, retained, level);
            _service.Register(PoolScope.Session, shared);
            level.End();

            _session.End();

            Assert.That(shared.NumberOfInstances, Is.EqualTo(0));
            Assert.That(retained.NumberOfInstances, Is.EqualTo(0));
            Assert.That(_service.PoolCount(PoolScope.Session), Is.EqualTo(0));
            Assert.Throws<InvalidOperationException>(() => _service.Register(PoolScope.Session, NewPool("Late")));
        }

        // ---- the unload rule ----

        [UnityTest]
        public IEnumerator Pooled_objects_leave_a_scene_before_it_unloads_and_everything_else_is_destroyed_with_it() {
            Assume.That(Application.isPlaying, "Unloading a scene needs PlayMode.");

            Scene home = SceneManager.GetActiveScene();
            Scene level = SceneManager.CreateScene("PoolServiceTests Level");
            SceneManager.SetActiveScene(level);

            var pool = NewPool("InLevel", 1);
            _service.Register(PoolScope.Session, pool);
            PoolBehavior spawned = pool.Spawn();
            GameObject notPooled = new GameObject("Not pooled");

            SceneManager.SetActiveScene(home);
            Assert.That(spawned.gameObject.scene, Is.EqualTo(level), "the pooled instance was created in the level's scene");
            Assert.That(notPooled.scene, Is.EqualTo(level));

            int moved = _service.ReleaseScene(level);
            AsyncOperation unload = SceneManager.UnloadSceneAsync(level);
            while (!unload.isDone) { yield return null; }

            Assert.That(moved, Is.EqualTo(1));
            Assert.That(spawned == null, Is.False, "the pooled instance survived the unload");
            Assert.That(spawned.gameObject.activeSelf, Is.False);
            Assert.That(spawned.transform.parent, Is.SameAs(_root));
            Assert.That(notPooled == null, Is.True);
            Assert.That(pool.NumberOfInstances, Is.EqualTo(1));
        }

        [Test]
        public void ReleaseScene_with_no_root_moves_nothing() {
            var rootless = new PoolService(_session);
            var pool = NewPool();
            rootless.Register(PoolScope.Session, pool);

            Assert.That(rootless.ReleaseScene(SceneManager.GetActiveScene()), Is.EqualTo(0));
        }

        // ---- ObjectPool pre-registers ----

        [Test]
        public void An_ObjectPool_registers_its_references_with_the_running_session_and_still_spawns() {
            using (var game = TestGame.Create()) {
                var objectPool = TestUtilities.CreateGameObject<ObjectPool>(name: "Authoring Pool");
                var reference = NewPool("Registered", 1);

                objectPool.AddPoolReference(reference);

                Assert.That(game.Session.Pools.Contains(reference), Is.True);
                Assert.That(game.Session.Pools.PoolCount(PoolScope.Session), Is.EqualTo(1));
                Assert.That(objectPool.Spawn("Registered"), Is.Not.Null);
            }
        }

        [Test]
        public void A_level_scope_ObjectPool_releases_its_pools_when_it_is_destroyed() {
            using (var game = TestGame.Create()) {
                var objectPool = TestUtilities.CreateGameObject<ObjectPool>(name: "Level Pool");
                typeof(ObjectPool).GetField("_scope", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(objectPool, PoolScope.Level);
                objectPool.AddPoolReference(NewPool("Local", 1));
                Assert.That(game.Session.Pools.PoolCount(PoolScope.Level), Is.EqualTo(1));

                UnityEngine.Object.DestroyImmediate(objectPool.gameObject);

                Assert.That(game.Session.Pools.PoolCount(PoolScope.Level), Is.EqualTo(0));
            }
        }
    }
}
