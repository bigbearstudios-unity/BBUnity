using System.Collections;
using System.Collections.Generic;
using BBUnity.Combat;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BBUnity.Interaction.Tests {

    /// <summary>A volume with no physics: the test says what touched it.</summary>
    public class TestTriggerVolume : TriggerVolume {

        public override SpatialShape Shape => SpatialShape.Circle(transform.position, 1f);

        public void Touch(GameObject occupant) { ReportEnter(occupant); }

        public void Leave(GameObject occupant) { ReportExit(occupant); }
    }

    public class TriggerVolumeTests {

        private TestTriggerVolume _volume;
        private readonly List<GameObject> _entered = new List<GameObject>();
        private readonly List<GameObject> _exited = new List<GameObject>();

        [SetUp]
        public void SetUp() {
            _volume = TestUtilities.CreateGameObject<TestTriggerVolume>(name: "Volume");
            _volume.Entered += (volume, occupant) => _entered.Add(occupant);
            _volume.Exited += (volume, occupant) => _exited.Add(occupant);
        }

        [TearDown]
        public void TearDown() {
            TestUtilities.DestroyRootObjectsInScene();
            _entered.Clear();
            _exited.Clear();
        }

        private static GameObject Thing(string name, int layer = 0) {
            GameObject thing = TestUtilities.CreateGameObject(name: name);
            thing.layer = layer;
            return thing;
        }

        private static void SetField(object target, string name, object value) {
            target.GetType().BaseType.GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(target, value);
        }

        [Test]
        public void An_occupant_enters_once_and_leaves_once() {
            GameObject thing = Thing("thing");

            _volume.Touch(thing);

            Assert.That(_entered, Is.EqualTo(new[] { thing }));
            Assert.That(_volume.Occupants, Is.EqualTo(new[] { thing }));
            Assert.That(_volume.IsOccupied, Is.True);

            _volume.Leave(thing);

            Assert.That(_exited, Is.EqualTo(new[] { thing }));
            Assert.That(_volume.IsOccupied, Is.False);
        }

        [Test]
        public void An_object_with_two_colliders_is_one_occupant_until_the_last_one_leaves() {
            GameObject thing = Thing("thing");

            _volume.Touch(thing);
            _volume.Touch(thing);
            Assert.That(_entered.Count, Is.EqualTo(1));
            Assert.That(_volume.Occupants.Count, Is.EqualTo(1));

            _volume.Leave(thing);
            Assert.That(_exited, Is.Empty, "one collider is still inside");

            _volume.Leave(thing);
            Assert.That(_exited.Count, Is.EqualTo(1));
        }

        [Test]
        public void The_filter_refuses_other_layers_and_a_refused_object_never_enters_or_leaves() {
            SetField(_volume, "_layers", (LayerMask)(1 << 3));
            GameObject wrong = Thing("wrong", 0);
            GameObject right = Thing("right", 3);

            _volume.Touch(wrong);
            _volume.Touch(right);
            _volume.Leave(wrong);

            Assert.That(_volume.Accepts(wrong), Is.False);
            Assert.That(_volume.Accepts(right), Is.True);
            Assert.That(_entered, Is.EqualTo(new[] { right }));
            Assert.That(_exited, Is.Empty);
            Assert.That(_volume.Occupants, Is.EqualTo(new[] { right }));
        }

        [Test]
        public void An_object_can_enter_again_after_leaving() {
            GameObject thing = Thing("thing");

            _volume.Touch(thing);
            _volume.Leave(thing);
            _volume.Touch(thing);

            Assert.That(_entered.Count, Is.EqualTo(2));
            Assert.That(_exited.Count, Is.EqualTo(1));
            Assert.That(_volume.IsOccupied, Is.True);
        }

        [Test]
        public void Leaving_without_having_entered_is_ignored() {
            _volume.Leave(Thing("stranger"));

            Assert.That(_exited, Is.Empty);
        }

        [Test]
        public void Occupied_mode_is_active_while_anyone_is_inside_and_Count_mode_waits_for_enough() {
            GameObject a = Thing("a");
            GameObject b = Thing("b");

            SetField(_volume, "_mode", TriggerMode.Occupied);
            Assert.That(_volume.IsActive, Is.False);
            _volume.Touch(a);
            Assert.That(_volume.IsActive, Is.True);

            SetField(_volume, "_mode", TriggerMode.Count);
            SetField(_volume, "_requiredCount", 2);
            Assert.That(_volume.IsActive, Is.False);
            _volume.Touch(b);
            Assert.That(_volume.IsActive, Is.True);

            SetField(_volume, "_mode", TriggerMode.Enter);
            Assert.That(_volume.IsActive, Is.False, "a pulse mode has no level");
        }

        [Test]
        public void An_object_destroyed_inside_is_dropped_from_the_occupants() {
            GameObject thing = Thing("thing");
            _volume.Touch(thing);

            Object.DestroyImmediate(thing);

            Assert.That(_volume.Occupants, Is.Empty);
            Assert.That(_volume.IsOccupied, Is.False);
        }

        [Test]
        public void Disabling_the_volume_sends_every_occupant_out() {
            GameObject a = Thing("a");
            GameObject b = Thing("b");
            _volume.Touch(a);
            _volume.Touch(b);

            _volume.enabled = false;

            Assert.That(_exited.Count, Is.EqualTo(2));
            Assert.That(_volume.IsOccupied, Is.False);
        }

        [Test]
        public void Entering_and_leaving_are_published_on_the_game_bus() {
            using (var game = TestGame.Create()) {
                var published = new List<string>();
                game.Root.Events.Subscribe<TriggerEntered>(game.Root.Lifetime, e => published.Add("in " + e.Occupant.name));
                game.Root.Events.Subscribe<TriggerExited>(game.Root.Lifetime, e => published.Add("out " + e.Occupant.name));
                GameObject thing = Thing("thing");

                _volume.Touch(thing);
                _volume.Leave(thing);

                Assert.That(published, Is.EqualTo(new[] { "in thing", "out thing" }));
            }
        }
    }

    public class TriggerVolume2DTests {

        private bool _wasIgnored;

        [SetUp]
        public void SetUp() {
            // The project's layer collision matrix may switch Default against Default off, which also stops trigger callbacks.
            _wasIgnored = Physics2D.GetIgnoreLayerCollision(0, 0);
            Physics2D.IgnoreLayerCollision(0, 0, false);
        }

        [TearDown]
        public void TearDown() {
            Physics2D.IgnoreLayerCollision(0, 0, _wasIgnored);
            TestUtilities.DestroyRootObjectsInScene();
        }

        [UnityTest]
        public IEnumerator A_2D_volume_reports_a_body_entering_and_leaving_through_physics_once_each() {
            Assume.That(Application.isPlaying, "Trigger callbacks need PlayMode physics.");

            GameObject area = TestUtilities.CreateGameObject(name: "Area");
            area.AddComponent<BoxCollider2D>().size = new Vector2(4f, 4f);
            var volume = area.AddComponent<TriggerVolume2D>();
            volume.GetComponent<Collider2D>().isTrigger = true;
            int entered = 0, exited = 0;
            volume.Entered += (v, o) => entered++;
            volume.Exited += (v, o) => exited++;

            GameObject body = TestUtilities.CreateGameObject(name: "Body");
            body.transform.position = new Vector3(10f, 0f, 0f);
            body.AddComponent<CircleCollider2D>().radius = 0.25f;
            body.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            body.AddComponent<CircleCollider2D>().radius = 0.1f;   // a second collider on the same body

            yield return new WaitForFixedUpdate();
            Assert.That(entered, Is.EqualTo(0));

            body.transform.position = Vector3.zero;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.That(entered, Is.EqualTo(1), "two colliders, one occupant");
            Assert.That(volume.Occupants.Count, Is.EqualTo(1));
            Assert.That(volume.Shape.Kind, Is.EqualTo(SpatialShapeKind.Box));

            body.transform.position = new Vector3(10f, 0f, 0f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.That(exited, Is.EqualTo(1));
            Assert.That(volume.IsOccupied, Is.False);
        }
    }
}
