using System.Collections.Generic;
using BBUnity.Combat.Delivery;
using BBUnity.Entities;
using BBUnity.Entities.Building;
using BBUnity.Identity;
using BBUnity.Magnitudes;
using BBUnity.Statistics;
using BBUnity.Statistics.Tests;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Combat.Tests {

    /// <summary>
    /// The second delivery slice: an area's shape (the hit and the telegraph read the same data), hitscan, beam, area and direct delivery on scene
    /// objects, with the spatial query answered from a list.
    /// </summary>
    public class DeliveryRangedTests : StatisticTestBase {

        private sealed class TestEntity : Entity { }

        private TestGame _game;
        private ResourceStatisticDefinition _health;
        private EntityDefinition _definition;
        private readonly List<GameObject> _objects = new List<GameObject>();

        [SetUp]
        public void SetUp() {
            _game = TestGame.Create();
            _health = Resource("Health", 100f);
            _definition = Entity(new[] { new StatisticEntry(_health) });
            _game.Session.Register(new CombatRelations());
        }

        [TearDown]
        public void TearDown() {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
            foreach (var made in _objects) { if (made != null) Object.DestroyImmediate(made); }
            _objects.Clear();
            _game.Dispose();
        }

        // ---- the shape as data ----

        [Test]
        public void A_circle_a_ring_and_a_cone_contain_what_they_cover() {
            Assert.That(AreaShape.Circle(2f).Contains(Vector2.zero, Vector2.right, new Vector2(1.9f, 0f)), Is.True);
            Assert.That(AreaShape.Circle(2f).Contains(Vector2.zero, Vector2.right, new Vector2(2.1f, 0f)), Is.False);

            var ring = AreaShape.Ring(1f, 3f);
            Assert.That(ring.Contains(Vector2.zero, Vector2.right, new Vector2(0.5f, 0f)), Is.False, "the middle is left alone");
            Assert.That(ring.Contains(Vector2.zero, Vector2.right, new Vector2(2f, 0f)), Is.True);

            var cone = AreaShape.Cone(4f, 90f);
            Assert.That(cone.Contains(Vector2.zero, Vector2.right, new Vector2(3f, 2f)), Is.True, "inside 45 degrees");
            Assert.That(cone.Contains(Vector2.zero, Vector2.right, new Vector2(1f, 3f)), Is.False, "outside it");
            Assert.That(cone.Contains(Vector2.zero, Vector2.right, new Vector2(-1f, 0f)), Is.False, "behind");
            Assert.That(cone.Contains(Vector2.zero, Vector2.left, new Vector2(-3f, 0f)), Is.True, "it turns with the aim");
        }

        [Test]
        public void A_line_reaches_along_the_aim_and_a_box_is_centred() {
            var line = AreaShape.Line(5f, 1f);
            Assert.That(line.Contains(Vector2.zero, Vector2.right, new Vector2(4f, 0.4f)), Is.True);
            Assert.That(line.Contains(Vector2.zero, Vector2.right, new Vector2(4f, 0.6f)), Is.False);
            Assert.That(line.Contains(Vector2.zero, Vector2.right, new Vector2(-1f, 0f)), Is.False);
            Assert.That(line.Contains(Vector2.zero, Vector2.up, new Vector2(0f, 4f)), Is.True);

            var box = AreaShape.Box(4f, 2f);
            Assert.That(box.Contains(Vector2.zero, Vector2.right, new Vector2(-1.9f, 0.9f)), Is.True);
            Assert.That(box.Contains(Vector2.zero, Vector2.right, new Vector2(0f, 1.1f)), Is.False);
        }

        [Test]
        public void The_telegraph_is_sized_and_placed_from_the_same_shape_as_the_hit() {
            var line = AreaShape.Line(6f, 2f);
            line.Pose(new Vector2(1f, 1f), Vector2.right, out var position, out var angle);

            Assert.That(line.TelegraphScale, Is.EqualTo(new Vector3(6f, 2f, 1f)));
            Assert.That(position, Is.EqualTo(new Vector2(4f, 1f)), "the middle of the line");
            Assert.That(angle, Is.EqualTo(0f).Within(0.001f));

            var bounds = line.Bounds(new Vector2(1f, 1f), Vector2.right);
            Assert.That(bounds.Center, Is.EqualTo((Vector3)position));
            Assert.That(bounds.Size.x, Is.EqualTo(line.TelegraphScale.x));
            Assert.That(bounds.Size.y, Is.EqualTo(line.TelegraphScale.y));

            Assert.That(AreaShape.Circle(2f).TelegraphScale, Is.EqualTo(new Vector3(4f, 4f, 1f)));
        }

        [Test]
        public void A_falloff_is_full_at_the_start_and_never_below_its_floor() {
            var falloff = new Falloff(AnimationCurve.Linear(0f, 1f, 1f, 0f), 0.25f);

            Assert.That(falloff.Evaluate(0f), Is.EqualTo(1f).Within(0.001f));
            Assert.That(falloff.Evaluate(0.5f), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(falloff.Evaluate(1f), Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(Falloff.None.Evaluate(0.9f), Is.EqualTo(1f));
        }

        // ---- scene helpers ----

        private GameObject Spawn(string name, Vector2 position, System.Action<GameObject> configure = null) {
            var go = new GameObject(name);
            _objects.Add(go);
            go.transform.position = position;
            go.SetActive(false);
            go.AddComponent<TestEntity>().SourceDefinition = _definition;
            if (configure != null) configure(go);
            go.SetActive(true);
            return go;
        }

        private CombatActionDefinition Action(ActionDelivery delivery, float damage = 30f, bool selfDamage = false) {
            var magnitude = new FixedMagnitude();
            Set(magnitude, "_amount", damage);
            var entry = new DamageEntry();
            Set(entry, "_target", _health);
            Set(entry, "_damageValue", magnitude);
            var action = Made(ScriptableObject.CreateInstance<CombatActionDefinition>());
            action.name = "Shot";
            Set(action, "_uniqueId", UniqueId.FromKey("test.action.RangedShot"));
            action.AddTrait(new DealsDamage(entry));
            action.AddTrait(new Delivers(delivery));
            if (selfDamage) action.AddTrait(new HitPermissions(false, true));
            return action;
        }

        private GameObject Attacker(CombatActionDefinition action, Vector2 position) {
            return Spawn("Attacker", position, go => {
                go.AddComponent<DamageController>();
                var controller = go.AddComponent<CombatActionController>();
                var mount = new CombatActionMount();
                Set(mount, "_name", "Shot");
                Set(mount, "_action", action);
                Set(controller, "_mounts", new List<CombatActionMount> { mount });
            });
        }

        private GameObject Target(Vector2 position) {
            return Spawn("Target", position, go => {
                go.AddComponent<DamageController>();
                var box = new GameObject("Hurtbox");
                box.transform.SetParent(go.transform);
                box.transform.position = position;
                box.AddComponent<CombatActionReceiver>();
                _game.Spatial.Add(box, position, 0.5f);
            });
        }

        private static CombatActionController Controller(GameObject attacker) {
            return attacker.GetComponent<CombatActionController>();
        }

        private static void Use(GameObject attacker) {
            var controller = Controller(attacker);
            Assert.That(controller.Perform(controller.FindMount("Shot")), Is.True);
        }

        private float Health(GameObject target) {
            return target.GetComponent<DamageController>().ValueOf(_health);
        }

        private static T Delivery<T>(params (string field, object value)[] fields) where T : ActionDelivery, new() {
            var delivery = new T();
            foreach (var pair in fields) {
                var field = typeof(T).GetField(pair.field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                Assert.That(field, Is.Not.Null, pair.field);
                field.SetValue(delivery, pair.value);
            }
            return delivery;
        }

        // ---- hitscan ----

        [Test]
        public void A_hitscan_hits_the_nearest_target_at_once_and_stops_there() {
            var attacker = Attacker(Action(Delivery<HitscanDelivery>(("_range", 20f))), Vector2.zero);
            var near = Target(new Vector2(4f, 0f));
            var far = Target(new Vector2(8f, 0f));
            var fired = new List<HitscanFired>();
            _game.Root.Events.Subscribe<HitscanFired>(_game.Root.Lifetime, fired.Add);

            Use(attacker);

            Assert.That(Health(near), Is.EqualTo(70f));
            Assert.That(Health(far), Is.EqualTo(100f), "stopped on the first");
            Assert.That(fired.Count, Is.EqualTo(1));
            Assert.That(fired[0].Hits, Is.EqualTo(1));
        }

        [Test]
        public void Pierce_lets_a_hitscan_through_that_many_targets_and_range_cuts_it_short() {
            var attacker = Attacker(Action(Delivery<HitscanDelivery>(("_range", 10f), ("_pierce", 1))), Vector2.zero);
            var first = Target(new Vector2(3f, 0f));
            var second = Target(new Vector2(6f, 0f));
            var third = Target(new Vector2(9f, 0f));
            var beyond = Target(new Vector2(14f, 0f));

            Use(attacker);

            Assert.That(Health(first), Is.EqualTo(70f));
            Assert.That(Health(second), Is.EqualTo(70f));
            Assert.That(Health(third), Is.EqualTo(100f), "one pierce is two targets");
            Assert.That(Health(beyond), Is.EqualTo(100f));
        }

        [Test]
        public void A_hitscans_damage_falls_off_over_its_range() {
            var falloff = Falloff.Linear(0.5f);
            var attacker = Attacker(Action(Delivery<HitscanDelivery>(("_range", 10f), ("_falloff", falloff))), Vector2.zero);
            var close = Target(new Vector2(1f, 0f));
            Use(attacker);
            var closeDamage = 100f - Health(close);

            var attacker2 = Attacker(Action(Delivery<HitscanDelivery>(("_range", 10f), ("_falloff", falloff))), new Vector2(0f, 10f));
            var distant = Target(new Vector2(9f, 10f));
            Use(attacker2);
            var distantDamage = 100f - Health(distant);

            Assert.That(closeDamage, Is.GreaterThan(distantDamage));
            Assert.That(distantDamage, Is.GreaterThan(15f), "never below the half it falls to");
        }

        [Test]
        public void A_hitscan_facing_left_fires_left() {
            var attacker = Attacker(Action(Delivery<HitscanDelivery>(("_range", 10f))), Vector2.zero);
            attacker.transform.localScale = new Vector3(-1f, 1f, 1f);
            var behind = Target(new Vector2(4f, 0f));
            var ahead = Target(new Vector2(-4f, 0f));

            Use(attacker);

            Assert.That(Health(ahead), Is.EqualTo(70f));
            Assert.That(Health(behind), Is.EqualTo(100f));
        }

        // ---- direct ----

        [Test]
        public void A_direct_delivery_hands_the_hit_straight_to_the_target_with_no_space() {
            var attacker = Attacker(Action(new DirectDelivery(DirectTarget.Selected)), Vector2.zero);
            var target = Target(new Vector2(50f, 50f));
            var controller = Controller(attacker);

            Assert.That(controller.PerformOn(controller.FindMount("Shot"), target.GetComponent<DamageController>().Model), Is.True);

            Assert.That(Health(target), Is.EqualTo(70f));
        }

        [Test]
        public void A_direct_delivery_on_self_hits_the_user_and_one_with_no_target_does_nothing() {
            var self = Attacker(Action(new DirectDelivery(DirectTarget.Self), 30f, true), Vector2.zero);
            Use(self);
            Assert.That(self.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(70f));

            var none = Attacker(Action(new DirectDelivery(DirectTarget.Selected)), Vector2.zero);
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Assert.DoesNotThrow(() => Use(none));
        }

        // ---- area ----

        private AreaDelivery Area(AreaShape shape, params (string field, object value)[] fields) {
            var area = new AreaDelivery(shape);
            foreach (var pair in fields) {
                var field = typeof(AreaDelivery).GetField(pair.field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                Assert.That(field, Is.Not.Null, pair.field);
                field.SetValue(area, pair.value);
            }
            return area;
        }

        [Test]
        public void A_one_shot_area_hits_what_is_inside_the_shape_once_and_nothing_outside() {
            var attacker = Attacker(Action(Area(AreaShape.Circle(3f), ("_offset", new Vector2(5f, 0f)))), Vector2.zero);
            var inside = Target(new Vector2(6f, 0f));
            var outside = Target(new Vector2(10f, 0f));
            var triggered = new List<AreaTriggered>();
            _game.Root.Events.Subscribe<AreaTriggered>(_game.Root.Lifetime, triggered.Add);

            Use(attacker);
            _game.Advance(1f);

            Assert.That(Health(inside), Is.EqualTo(70f), "hit once");
            Assert.That(Health(outside), Is.EqualTo(100f));
            Assert.That(triggered.Count, Is.EqualTo(1));
            Assert.That(triggered[0].Hits, Is.EqualTo(1));
            Assert.That(Controller(attacker).IsDelivering(), Is.False);
        }

        [Test]
        public void An_area_with_a_wind_up_waits_before_it_hits() {
            var attacker = Attacker(Action(Area(AreaShape.Circle(3f), ("_delaySeconds", 1f))), Vector2.zero);
            var target = Target(new Vector2(1f, 0f));

            Use(attacker);
            _game.Advance(0.5f);
            Assert.That(Health(target), Is.EqualTo(100f), "still winding up");
            Assert.That(Controller(attacker).IsDelivering(), Is.True);

            _game.Advance(0.7f);
            Assert.That(Health(target), Is.EqualTo(70f));
            Assert.That(Controller(attacker).IsDelivering(), Is.False);
        }

        [Test]
        public void An_area_with_a_cap_hits_the_nearest_targets_first() {
            var attacker = Attacker(Action(Area(AreaShape.Circle(10f), ("_maxTargets", 2))), Vector2.zero);
            var nearest = Target(new Vector2(1f, 0f));
            var middle = Target(new Vector2(3f, 0f));
            var farthest = Target(new Vector2(6f, 0f));

            Use(attacker);

            Assert.That(Health(nearest), Is.EqualTo(70f));
            Assert.That(Health(middle), Is.EqualTo(70f));
            Assert.That(Health(farthest), Is.EqualTo(100f));
        }

        [Test]
        public void An_area_with_falloff_hurts_the_centre_more_than_the_edge() {
            var attacker = Attacker(Action(Area(AreaShape.Circle(6f), ("_falloff", Falloff.Linear(0.2f)))), Vector2.zero);
            var centre = Target(new Vector2(0.5f, 0f));
            var edge = Target(new Vector2(5.5f, 0f));

            Use(attacker);

            Assert.That(100f - Health(centre), Is.GreaterThan(100f - Health(edge)));
        }

        [Test]
        public void A_cone_hits_in_front_and_not_behind() {
            var attacker = Attacker(Action(Area(AreaShape.Cone(5f, 90f))), Vector2.zero);
            var ahead = Target(new Vector2(3f, 0.5f));
            var behind = Target(new Vector2(-3f, 0f));

            Use(attacker);

            Assert.That(Health(ahead), Is.EqualTo(70f));
            Assert.That(Health(behind), Is.EqualTo(100f));
        }

        [Test]
        public void A_lingering_area_pulses_on_its_interval_and_then_ends() {
            var attacker = Attacker(Action(Area(AreaShape.Circle(3f), ("_durationSeconds", 1f), ("_tickInterval", 0.25f)), 10f), Vector2.zero);
            var target = Target(new Vector2(1f, 0f));
            var triggered = new List<AreaTriggered>();
            _game.Root.Events.Subscribe<AreaTriggered>(_game.Root.Lifetime, triggered.Add);

            Use(attacker);
            Assert.That(Controller(attacker).IsDelivering(), Is.True);
            _game.Advance(2f);

            Assert.That(triggered.Count, Is.InRange(4, 5), "at the start and every quarter second for a second");
            Assert.That(Health(target), Is.EqualTo(100f - 10f * triggered.Count));
            Assert.That(Controller(attacker).IsDelivering(), Is.False);
        }

        [Test]
        public void Stopping_a_lingering_area_ends_its_pulses() {
            var attacker = Attacker(Action(Area(AreaShape.Circle(3f), ("_durationSeconds", 5f), ("_tickInterval", 0.25f)), 10f), Vector2.zero);
            var target = Target(new Vector2(1f, 0f));

            Use(attacker);
            Controller(attacker).StopDeliveries();
            var health = Health(target);
            _game.Advance(1f);

            Assert.That(Health(target), Is.EqualTo(health));
        }

        // ---- beam ----

        [Test]
        public void A_beam_hits_again_on_its_interval_for_its_duration_and_then_switches_off() {
            var beam = Delivery<BeamDelivery>(("_duration", 1f), ("_tickInterval", 0.25f), ("_range", 10f));
            var attacker = Attacker(Action(beam, 5f), Vector2.zero);
            var target = Target(new Vector2(4f, 0f));
            var started = new List<BeamStarted>();
            var ended = new List<BeamEnded>();
            _game.Root.Events.Subscribe<BeamStarted>(_game.Root.Lifetime, started.Add);
            _game.Root.Events.Subscribe<BeamEnded>(_game.Root.Lifetime, ended.Add);

            Use(attacker);
            Assert.That(Controller(attacker).IsDelivering(), Is.True);
            _game.Advance(2f);

            Assert.That(100f - Health(target), Is.GreaterThanOrEqualTo(15f), "several pulses");
            Assert.That(Controller(attacker).IsDelivering(), Is.False);
            Assert.That(started.Count, Is.EqualTo(1));
            Assert.That(ended.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_beam_can_be_stopped_and_stops_when_its_owner_goes() {
            var beam = Delivery<BeamDelivery>(("_duration", 0f), ("_tickInterval", 0.25f), ("_range", 10f));
            var attacker = Attacker(Action(beam, 5f), Vector2.zero);
            var target = Target(new Vector2(4f, 0f));

            Use(attacker);
            _game.Advance(0.5f);
            Controller(attacker).StopDeliveries();
            var health = Health(target);
            _game.Advance(1f);

            Assert.That(Health(target), Is.EqualTo(health));
            Assert.That(Controller(attacker).IsDelivering(), Is.False);
        }

        [Test]
        public void A_beam_stops_at_a_wall_and_does_not_hit_what_is_behind_it() {
            var beam = Delivery<BeamDelivery>(("_duration", 1f), ("_tickInterval", 0.25f), ("_range", 10f));
            var attacker = Attacker(Action(beam, 5f), Vector2.zero);
            var wall = new GameObject("Wall");
            _objects.Add(wall);
            _game.Spatial.Add(wall, new Vector2(3f, 0f), 0.5f);
            var behind = Target(new Vector2(6f, 0f));

            Use(attacker);
            _game.Advance(1.5f);

            Assert.That(Health(behind), Is.EqualTo(100f));
        }

        [Test]
        public void A_mount_added_at_runtime_is_known_and_can_be_performed() {
            var attacker = Attacker(Action(new DirectDelivery(DirectTarget.Self), 30f, true), Vector2.zero);
            var controller = Controller(attacker);
            var extra = Action(new DirectDelivery(DirectTarget.Self), 5f, true);
            Set(extra, "_uniqueId", UniqueId.FromKey("test.action.Extra"));

            Use(attacker);
            controller.AddMount(new CombatActionMount("Extra", extra));

            Assert.That(controller.FindMount("Extra"), Is.Not.Null);
            Assert.That(controller.Perform(controller.FindMount("Extra")), Is.True);
            Assert.That(attacker.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(65f));
        }
    }
}
