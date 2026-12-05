using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BBUnity.Movement.Tests {

    /// <summary>A real platforming body, where physics has its say too.</summary>
    public class PlatformingBodyTests {

        private GameObject _body;
        private GameObject _platform;
        private MovementProfileDefinition _profile;
        private CollisionProfileDefinition _collision;
        private bool _ignoredDefaults;

        // Whether layers collide is a project setting, so the tests say for themselves that the default layer does.
        [SetUp]
        public void SetUp() {
            _ignoredDefaults = Physics2D.GetIgnoreLayerCollision(0, 0);
            Physics2D.IgnoreLayerCollision(0, 0, false);
        }

        [TearDown]
        public void TearDown() {
            Physics2D.IgnoreLayerCollision(0, 0, _ignoredDefaults);
            Object.Destroy(_body);
            Object.Destroy(_platform);
            Object.Destroy(_profile);
            Object.Destroy(_collision);
        }

        // Both are on the default layer, so no layers of the project's are needed. The probe does not see the body's own collider, which
        // it starts inside.
        [UnityTest]
        public IEnumerator APlatformBeingDroppedThroughIsNotStoodOn() {
            _platform = new GameObject("Platform");
            _platform.transform.position = new Vector3(600f, 499.5f, 0f);
            _platform.AddComponent<BoxCollider2D>().size = new Vector2(4f, 1f);
            _collision = ScriptableObject.CreateInstance<CollisionProfileDefinition>();
            _collision.Configure(0, 1 << 0, 0.05f);

            // Dropped from just above the platform, whose top is at 500, to come to rest on it as a body in a level does.
            _body = new GameObject("Body");
            _body.transform.position = new Vector3(600f, 501.2f, 0f);
            _body.AddComponent<CapsuleCollider2D>().size = new Vector2(0.7f, 1.5f);
            var movement = _body.AddComponent<PlatformingMovementController>();
            movement.CollisionProfile = _collision;
            for (var i = 0; i < 50; i++) yield return new WaitForFixedUpdate();
            Assert.IsTrue(movement.State.IsGrounded, "Standing on it first, at " + movement.transform.position.y);

            movement.TogglePlatformCollision();
            // The very next step, while the body is still resting on the surface it is dropping through.
            yield return new WaitForFixedUpdate();

            Assert.IsFalse(movement.State.IsGrounded);
        }

        [UnityTest]
        public IEnumerator OnlyAPlatformOffersADrop() {
            _platform = new GameObject("Floor");
            _platform.transform.position = new Vector3(700f, 499.5f, 0f);
            _platform.AddComponent<BoxCollider2D>().size = new Vector2(4f, 1f);
            _collision = ScriptableObject.CreateInstance<CollisionProfileDefinition>();

            _body = new GameObject("Body");
            _body.transform.position = new Vector3(700f, 501.2f, 0f);
            _body.AddComponent<CapsuleCollider2D>().size = new Vector2(0.7f, 1.5f);
            var movement = _body.AddComponent<PlatformingMovementController>();
            movement.CollisionProfile = _collision;

            // The same floor, first as a one-way platform and then as solid ground.
            _collision.Configure(0, 1 << 0, 0.05f);
            for (var i = 0; i < 50; i++) yield return new WaitForFixedUpdate();
            Assert.IsTrue(movement.CanDropThroughPlatform, "On a platform.");

            _collision.Configure(1 << 0, 0, 0.05f);
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(movement.State.IsGrounded);
            Assert.IsFalse(movement.CanDropThroughPlatform, "On solid ground.");
        }

        [UnityTest]
        public IEnumerator ADashThatHoldsItsHeightDoesNotSink() {
            var dash = new Dash(10f, 10f, 0f, holdHeight: true);
            _profile = ScriptableObject.CreateInstance<MovementProfileDefinition>();
            _profile.AddAbility(dash);

            // Far from anything another test may have left behind.
            _body = new GameObject("Body");
            _body.transform.position = new Vector3(500f, 500f, 0f);
            _body.AddComponent<CapsuleCollider2D>();
            var movement = _body.AddComponent<PlatformingMovementController>();
            movement.Profile = _profile;
            var rigidbody = _body.GetComponent<Rigidbody2D>();
            rigidbody.gravityScale = 3f;

            Assert.IsTrue(movement.TryStartAbility(dash, Vector2.right));
            for (var i = 0; i < 10; i++) yield return new WaitForFixedUpdate();

            Assert.AreEqual(500f, rigidbody.position.y, 0.001f);
            Assert.Greater(rigidbody.position.x, 501f);
        }
    }
}
