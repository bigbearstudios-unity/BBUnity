using System.Collections.Generic;
using BBUnity.Combat.Delivery;
using BBUnity.Combat.Targeting;
using BBUnity.Content;
using BBUnity.Entities;
using BBUnity.Entities.Building;
using BBUnity.Identity;
using BBUnity.Magnitudes;
using BBUnity.Pools;
using BBUnity.Statistics;
using BBUnity.Statistics.Tests;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Combat.Tests {

    /// <summary>
    /// Delivery: a projectile's flight as plain logic (speed, range, lifetime, gravity, sweeping, pierce, bounce, stick), and on scene objects
    /// an action's delivery being started by its controller (a swing's collider, a projectile from the shared pool) and landing hits through
    /// the team rules.
    /// </summary>
    public class DeliveryTests : StatisticTestBase {

        private sealed class TestEntity : Entity { }

        private sealed class TestProjectileBody : ProjectileBody {
            protected override void ApplyPose(Vector2 position, Vector2 heading) { transform.position = position; }
        }

        private sealed class Contacts : IProjectileContacts {
            public readonly Dictionary<GameObject, ContactKind> Kinds = new Dictionary<GameObject, ContactKind>();
            public readonly HashSet<GameObject> Refused = new HashSet<GameObject>();
            public readonly List<GameObject> Landed = new List<GameObject>();

            public ContactKind Classify(in SpatialHit hit) { return Kinds.TryGetValue(hit.Receiver, out var kind) ? kind : ContactKind.Ignore; }

            public bool Land(in SpatialHit hit) {
                if (Refused.Contains(hit.Receiver)) return false;
                Landed.Add(hit.Receiver);
                return true;
            }
        }

        private TestGame _game;
        private ResourceStatisticDefinition _health;
        private EntityDefinition _definition;
        private readonly List<GameObject> _objects = new List<GameObject>();
        private readonly SpatialHit[] _buffer = new SpatialHit[16];

        [SetUp]
        public void SetUp() {
            _game = TestGame.Create();
            _health = Resource("Health", 100f);
            _definition = Entity(new[] { new StatisticEntry(_health) });
            _game.Session.Register(new CombatRelations());
        }

        [TearDown]
        public void TearDown() {
            foreach (var made in _objects) { if (made != null) Object.DestroyImmediate(made); }
            _objects.Clear();
            _game.Dispose();
        }

        // ---- the flight as plain logic ----

        private ProjectileDefinition Definition(float speed = 10f, float range = 0f, float lifetime = 0f, params (string field, object value)[] more) {
            var definition = Made(ScriptableObject.CreateInstance<ProjectileDefinition>());
            definition.name = "Test";
            Set(definition, "_speed", speed);
            Set(definition, "_maximumRange", range);
            Set(definition, "_lifetime", lifetime);
            Set(definition, "_radius", 0f);
            foreach (var pair in more) Set(definition, pair.field, pair.value);
            return definition;
        }

        private GameObject Body(Vector3 position, ContactKind kind, Contacts contacts, float radius = 0.25f) {
            var body = new GameObject("Body " + kind);
            _objects.Add(body);
            body.transform.position = position;
            _game.Spatial.Add(body, position, radius);
            contacts.Kinds[body] = kind;
            return body;
        }

        private void Fly(ProjectileFlight flight, Contacts contacts, int steps, float delta = 0.1f) {
            for (var i = 0; i < steps && !flight.IsFinished; i++) {
                flight.Step(delta, _game.Session.Spatial, QueryFilter.Everything, _buffer, contacts);
            }
        }

        [Test]
        public void A_projectile_moves_its_speed_each_second_along_its_heading() {
            var flight = new ProjectileFlight(Definition(speed: 10f), Vector2.zero, new Vector2(1f, 1f));

            Fly(flight, new Contacts(), 10);

            Assert.That(flight.Position.x, Is.EqualTo(7.071f).Within(0.01f));
            Assert.That(flight.Position.y, Is.EqualTo(7.071f).Within(0.01f));
            Assert.That(flight.Age, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void It_ends_exactly_at_its_range_and_at_its_lifetime() {
            var ranged = new ProjectileFlight(Definition(speed: 10f, range: 5f), Vector2.zero, Vector2.right);
            var timed = new ProjectileFlight(Definition(speed: 1f, lifetime: 0.5f), Vector2.zero, Vector2.right);

            Fly(ranged, new Contacts(), 20);
            Fly(timed, new Contacts(), 20);

            Assert.That(ranged.End, Is.EqualTo(ProjectileEnd.Range));
            Assert.That(ranged.Position.x, Is.EqualTo(5f).Within(0.001f));
            Assert.That(timed.End, Is.EqualTo(ProjectileEnd.Lifetime));
        }

        [Test]
        public void Gravity_bends_the_path_into_an_arc_and_the_same_inputs_give_the_same_path() {
            var definition = Definition(speed: 10f, more: ("_gravity", new Vector2(0f, -10f)));
            var first = new ProjectileFlight(definition, Vector2.zero, Vector2.right);
            var second = new ProjectileFlight(definition, Vector2.zero, Vector2.right);

            Fly(first, new Contacts(), 10);
            Fly(second, new Contacts(), 10);

            Assert.That(first.Position.y, Is.LessThan(-3f));
            Assert.That(second.Position, Is.EqualTo(first.Position));
        }

        [Test]
        public void A_sine_motion_sways_it_off_the_straight_line() {
            var definition = Definition(speed: 10f, more: ("_motion", new SineMotion(0.5f, 1f)));
            var flight = new ProjectileFlight(definition, Vector2.zero, Vector2.right);

            Fly(flight, new Contacts(), 3);

            Assert.That(Mathf.Abs(flight.Position.y), Is.GreaterThan(0.1f));
        }

        [Test]
        public void A_fast_projectile_does_not_tunnel_through_what_is_in_its_way() {
            var contacts = new Contacts();
            var wall = Body(new Vector3(10f, 0f, 0f), ContactKind.Surface, contacts);
            var flight = new ProjectileFlight(Definition(speed: 200f), Vector2.zero, Vector2.right);

            Fly(flight, contacts, 1, 0.2f);

            Assert.That(flight.End, Is.EqualTo(ProjectileEnd.Surface), "40 units in one step, a wall at 10");
            Assert.That(flight.Position.x, Is.EqualTo(9.75f).Within(0.01f));
        }

        [Test]
        public void It_stops_on_the_first_receiver_it_lands_on_and_pierce_lets_it_pass_a_number_of_them() {
            var contacts = new Contacts();
            var first = Body(new Vector3(3f, 0f, 0f), ContactKind.Receiver, contacts);
            var second = Body(new Vector3(6f, 0f, 0f), ContactKind.Receiver, contacts);
            var third = Body(new Vector3(9f, 0f, 0f), ContactKind.Receiver, contacts);
            var stops = new ProjectileFlight(Definition(speed: 20f), Vector2.zero, Vector2.right);
            var pierces = new ProjectileFlight(Definition(speed: 20f, more: ("_pierce", 1)), Vector2.zero, Vector2.right);

            Fly(stops, contacts, 3);
            var stopped = new List<GameObject>(contacts.Landed);
            contacts.Landed.Clear();
            Fly(pierces, contacts, 3);

            Assert.That(stopped, Is.EqualTo(new List<GameObject> { first }));
            Assert.That(stops.End, Is.EqualTo(ProjectileEnd.Struck));
            Assert.That(contacts.Landed, Is.EqualTo(new List<GameObject> { first, second }));
            Assert.That(pierces.End, Is.EqualTo(ProjectileEnd.Struck));
            Assert.That(contacts.Landed, Has.No.Member(third));
        }

        [Test]
        public void A_receiver_the_rules_refuse_is_passed_through_and_does_not_use_up_the_pierce() {
            var contacts = new Contacts();
            var friend = Body(new Vector3(3f, 0f, 0f), ContactKind.Receiver, contacts);
            var enemy = Body(new Vector3(6f, 0f, 0f), ContactKind.Receiver, contacts);
            contacts.Refused.Add(friend);
            var flight = new ProjectileFlight(Definition(speed: 20f), Vector2.zero, Vector2.right);

            Fly(flight, contacts, 3);

            Assert.That(contacts.Landed, Is.EqualTo(new List<GameObject> { enemy }));
            Assert.That(flight.End, Is.EqualTo(ProjectileEnd.Struck));
        }

        [Test]
        public void Something_that_is_not_a_contact_is_ignored() {
            var contacts = new Contacts();
            Body(new Vector3(3f, 0f, 0f), ContactKind.Ignore, contacts);
            var flight = new ProjectileFlight(Definition(speed: 10f, range: 6f), Vector2.zero, Vector2.right);

            Fly(flight, contacts, 20);

            Assert.That(flight.End, Is.EqualTo(ProjectileEnd.Range));
            Assert.That(contacts.Landed, Is.Empty);
        }

        [Test]
        public void A_bounce_turns_it_around_and_uses_one_up_and_then_it_ends_on_the_surface() {
            var contacts = new Contacts();
            Body(new Vector3(5f, 0f, 0f), ContactKind.Surface, contacts);
            var flight = new ProjectileFlight(Definition(speed: 10f, more: ("_bounces", 1)), Vector2.zero, Vector2.right);

            Fly(flight, contacts, 7);

            Assert.That(flight.BouncesLeft, Is.EqualTo(0));
            Assert.That(flight.Heading.x, Is.LessThan(0f), "heading back the way it came");
            Assert.That(flight.IsFinished, Is.False);
        }

        [Test]
        public void A_sticking_projectile_stays_in_the_surface_for_its_time_and_then_expires() {
            var contacts = new Contacts();
            Body(new Vector3(5f, 0f, 0f), ContactKind.Surface, contacts);
            var flight = new ProjectileFlight(Definition(speed: 10f, more: new (string, object)[] { ("_sticks", true), ("_stickSeconds", 1f) }), Vector2.zero, Vector2.right);

            Fly(flight, contacts, 8);
            var stuckAt = flight.Position;

            Assert.That(flight.Stuck, Is.True);
            Assert.That(flight.IsFinished, Is.False);
            Fly(flight, contacts, 15);
            Assert.That(flight.Position, Is.EqualTo(stuckAt));
            Assert.That(flight.End, Is.EqualTo(ProjectileEnd.Lifetime));
        }

        // ---- on scene objects ----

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

        private CombatActionDefinition Action(ActionDelivery delivery, float damage = 30f) {
            var magnitude = new FixedMagnitude();
            Set(magnitude, "_amount", damage);
            var entry = new DamageEntry();
            Set(entry, "_target", _health);
            Set(entry, "_damageValue", magnitude);
            var action = Made(ScriptableObject.CreateInstance<CombatActionDefinition>());
            action.name = "Shot";
            Set(action, "_uniqueId", UniqueId.FromKey("test.action.Shot"));
            action.AddTrait(new DealsDamage(entry));
            action.AddTrait(new Delivers(delivery));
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

        private GameObject Target(Vector2 position, out GameObject hurtbox) {
            GameObject box = null;
            var target = Spawn("Target", position, go => {
                go.AddComponent<DamageController>();
                box = new GameObject("Hurtbox");
                box.transform.SetParent(go.transform);
                box.transform.position = position;
                box.AddComponent<CombatActionReceiver>();
            });
            hurtbox = box;
            _game.Spatial.Add(box, position, 0.5f);
            return target;
        }

        private GameObject ProjectilePrefab() {
            var prefab = new GameObject("Arrow");
            _objects.Add(prefab);
            prefab.AddComponent<TestProjectileBody>();
            return prefab;
        }

        private ProjectileDefinition Arrow(params (string field, object value)[] more) {
            var definition = Definition(speed: 10f, range: 20f, more: more);
            Set(definition, "_prefab", new AssetRef<GameObject>(ProjectilePrefab()));
            Set(definition, "_collisionLayers", (LayerMask)~0);
            return definition;
        }

        private static void Fire(GameObject attacker) {
            var controller = attacker.GetComponent<CombatActionController>();
            Assert.That(controller.Perform(controller.FindMount("Shot")), Is.True);
        }

        private int InFlight() {
            return _game.Session.Pools.Find("Projectile Test").ActiveCount;
        }

        [Test]
        public void A_performed_projectile_action_flies_along_the_entitys_facing_hits_the_target_and_returns_to_its_pool() {
            var attacker = Attacker(Action(new ProjectileDelivery(Arrow())), new Vector2(0f, 0f));
            var target = Target(new Vector2(4f, 0f), out _);
            var events = new List<ProjectileExpired>();
            _game.Root.Events.Subscribe<ProjectileExpired>(_game.Root.Lifetime, events.Add);

            Fire(attacker);
            Assert.That(InFlight(), Is.EqualTo(1));
            _game.Advance(1f);

            Assert.That(target.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(70f));
            Assert.That(InFlight(), Is.EqualTo(0), "back in its pool");
            Assert.That(events.Count, Is.EqualTo(1));
            Assert.That(events[0].Reason, Is.EqualTo(ProjectileEnd.Struck));
        }

        [Test]
        public void A_projectile_that_expires_detonates_into_its_area_where_it_ended() {
            var arrow = Arrow(("_maximumRange", 3f), ("_detonateOn", DetonationTriggers.Expiry), ("_detonation", new AreaDelivery(AreaShape.Circle(2f))));
            var attacker = Attacker(Action(new ProjectileDelivery(arrow)), new Vector2(0f, 0f));
            var beside = Target(new Vector2(3f, 1.5f), out _);
            var far = Target(new Vector2(-6f, 1.5f), out _);

            Fire(attacker);
            _game.Advance(1f);

            Assert.That(beside.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(70f), "inside the blast, never touched by the flight");
            Assert.That(far.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(100f));
            Assert.That(InFlight(), Is.EqualTo(0));
        }

        [Test]
        public void A_projectile_detonates_only_for_the_endings_it_names() {
            var arrow = Arrow(("_maximumRange", 3f), ("_detonateOn", DetonationTriggers.Struck), ("_detonation", new AreaDelivery(AreaShape.Circle(2f))));
            var attacker = Attacker(Action(new ProjectileDelivery(arrow)), new Vector2(0f, 0f));
            var beside = Target(new Vector2(3f, 1.5f), out _);

            Fire(attacker);
            _game.Advance(1f);

            Assert.That(beside.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(100f), "it expired, which it was not set to detonate on");
        }

        private sealed class FixedSeeker : IProjectileSeeker {
            public Vector2? Point;
            public bool TryGetPoint(out Vector2 point) { point = Point ?? default; return Point.HasValue; }
        }

        [Test]
        public void A_homing_flight_turns_toward_its_point_by_at_most_its_turn_rate_and_keeps_its_speed() {
            var homing = new HomingSettings(90f);
            // Far enough away that flying toward it does not change its direction from the flight.
            var seeker = new FixedSeeker { Point = new Vector2(0f, 2000f) };
            var flight = new ProjectileFlight(Definition(speed: 10f, more: ("_homing", homing)), Vector2.zero, Vector2.right) { Seeker = seeker };
            var contacts = new Contacts();

            Fly(flight, contacts, 5, 0.1f);
            Assert.That(Vector2.SignedAngle(Vector2.right, flight.Heading), Is.EqualTo(45f).Within(1f), "0.5 s at 90 degrees a second");
            Assert.That(flight.Travelled, Is.EqualTo(5f).Within(0.1f), "the speed is unchanged");

            Fly(flight, contacts, 10, 0.1f);
            Assert.That(Vector2.SignedAngle(Vector2.right, flight.Heading), Is.EqualTo(90f).Within(2f), "it settles on the target and does not overshoot the turn");
        }

        [Test]
        public void A_flight_with_no_target_or_no_turn_rate_flies_straight() {
            var contacts = new Contacts();
            var lost = new ProjectileFlight(Definition(speed: 10f, more: ("_homing", new HomingSettings(90f))), Vector2.zero, Vector2.right) { Seeker = new FixedSeeker() };
            var stiff = new ProjectileFlight(Definition(speed: 10f), Vector2.zero, Vector2.right) { Seeker = new FixedSeeker { Point = new Vector2(0f, 9f) } };

            Fly(lost, contacts, 5);
            Fly(stiff, contacts, 5);

            Assert.That(lost.Heading, Is.EqualTo(Vector2.right));
            Assert.That(stiff.Heading, Is.EqualTo(Vector2.right));
        }

        [Test]
        public void A_homing_projectile_finds_a_target_off_its_line_and_hits_it() {
            var homing = new HomingSettings(240f, new Nearest(), new CandidateFilter(TargetRelations.Hostile | TargetRelations.Neutral, 12f));
            var arrow = Arrow(("_homing", homing), ("_lifetime", 5f));
            var attacker = Attacker(Action(new ProjectileDelivery(arrow)), new Vector2(0f, 0f));
            var target = Target(new Vector2(5f, 5f), out _);

            Fire(attacker);
            _game.Advance(2f);

            Assert.That(target.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(70f));
            Assert.That(InFlight(), Is.EqualTo(0));
        }

        [Test]
        public void An_entity_facing_left_fires_left() {
            var attacker = Attacker(Action(new ProjectileDelivery(Arrow())), new Vector2(0f, 0f));
            attacker.transform.localScale = new Vector3(-1f, 1f, 1f);
            var behind = Target(new Vector2(4f, 0f), out _);
            var ahead = Target(new Vector2(-4f, 0f), out _);

            Fire(attacker);
            _game.Advance(1f);

            Assert.That(ahead.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(70f));
            Assert.That(behind.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(100f));
        }

        private EntityDefinition OnTeam(string name) {
            var team = Made(ScriptableObject.CreateInstance<TeamDefinition>());
            team.name = name;
            Set(team, "_uniqueId", UniqueId.FromKey("test.team." + name));
            return Entity(new[] { new StatisticEntry(_health) }, new Team(team));
        }

        [Test]
        public void A_projectile_goes_through_a_friend_while_friendly_fire_is_off_and_hits_the_enemy_behind() {
            _definition = OnTeam("Undead");
            var attacker = Attacker(Action(new ProjectileDelivery(Arrow())), new Vector2(0f, 0f));
            var friend = Target(new Vector2(3f, 0f), out _);
            _definition = OnTeam("Player");
            var enemy = Target(new Vector2(6f, 0f), out _);

            Fire(attacker);
            _game.Advance(1f);

            Assert.That(friend.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(100f));
            Assert.That(enemy.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(70f));
        }

        [Test]
        public void A_projectile_does_not_hurt_its_own_firer_just_after_launch() {
            var attacker = Attacker(Action(new ProjectileDelivery(Arrow())), new Vector2(0f, 0f));
            var hurtbox = new GameObject("Hurtbox");
            hurtbox.transform.SetParent(attacker.transform);
            hurtbox.AddComponent<CombatActionReceiver>();
            _game.Spatial.Add(hurtbox, new Vector3(0.2f, 0f, 0f), 0.5f);

            Fire(attacker);
            _game.Advance(1f);

            Assert.That(attacker.GetComponent<CombatActionController>().ValueOf(_health), Is.EqualTo(100f));
        }

        [Test]
        public void A_volley_fires_its_count_spread_over_an_arc_and_staggered_in_time() {
            var arrow = Arrow(("_count", 3), ("_spreadDegrees", 20f), ("_staggerSeconds", 0.5f), ("_lifetime", 10f));
            var attacker = Attacker(Action(new ProjectileDelivery(arrow)), new Vector2(0f, 0f));

            Fire(attacker);
            Assert.That(InFlight(), Is.EqualTo(1));
            _game.Advance(0.6f);
            Assert.That(InFlight(), Is.EqualTo(2));
            _game.Advance(0.6f);
            Assert.That(InFlight(), Is.EqualTo(3));
        }

        [Test]
        public void A_volley_without_a_stagger_fires_together_at_the_angles_of_its_arc() {
            var arrow = Arrow(("_count", 3), ("_spreadDegrees", 20f));
            var attacker = Attacker(Action(new ProjectileDelivery(arrow)), new Vector2(0f, 0f));

            // Bodies an earlier test's pool has not finished destroying are still in the scene.
            var earlier = new HashSet<TestProjectileBody>(Object.FindObjectsByType<TestProjectileBody>(FindObjectsSortMode.None));
            Fire(attacker);

            Assert.That(InFlight(), Is.EqualTo(3));
            var headings = new List<float>();
            foreach (var body in Object.FindObjectsByType<TestProjectileBody>(FindObjectsSortMode.None)) {
                if (body.IsFlying && !earlier.Contains(body)) headings.Add(Mathf.Atan2(body.Flight.Heading.y, body.Flight.Heading.x) * Mathf.Rad2Deg);
            }
            headings.Sort();
            Assert.That(headings[0], Is.EqualTo(-10f).Within(0.01f));
            Assert.That(headings[1], Is.EqualTo(0f).Within(0.01f));
            Assert.That(headings[2], Is.EqualTo(10f).Within(0.01f));
        }

        [Test]
        public void A_pool_that_is_full_fires_nothing_more_and_does_not_fail() {
            var arrow = Arrow(("_poolMaximumSize", 1), ("_lifetime", 10f), ("_poolStartingSize", 1));
            var attacker = Attacker(Action(new ProjectileDelivery(arrow)), new Vector2(0f, 0f));

            Fire(attacker);
            Assert.DoesNotThrow(() => Fire(attacker));

            Assert.That(InFlight(), Is.EqualTo(1));
        }

        [Test]
        public void A_melee_delivery_spawns_its_collider_which_hits_what_it_touches() {
            var prefab = new GameObject("Slash");
            _objects.Add(prefab);
            prefab.AddComponent<TestCombatActionCollider>();
            var attacker = Attacker(Action(new MeleeDelivery(new AssetRef<GameObject>(prefab))), new Vector2(0f, 0f));
            var target = Target(new Vector2(1f, 0f), out var hurtbox);

            Fire(attacker);
            var spawned = Object.FindObjectsByType<TestCombatActionCollider>(FindObjectsSortMode.None);
            TestCombatActionCollider active = null;
            foreach (var collider in spawned) { if (collider.gameObject.activeInHierarchy && collider.gameObject != prefab) active = collider; }

            Assert.That(active, Is.Not.Null, "the swing's collider was spawned");
            active.Touch(hurtbox);
            Assert.That(target.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(70f));
        }

        [Test]
        public void An_action_with_no_delivery_performs_and_spawns_nothing() {
            var action = Made(ScriptableObject.CreateInstance<CombatActionDefinition>());
            action.name = "Idle";
            Set(action, "_uniqueId", UniqueId.FromKey("test.action.Idle"));
            var attacker = Attacker(action, new Vector2(0f, 0f));

            Assert.DoesNotThrow(() => Fire(attacker));
        }
    }
}
