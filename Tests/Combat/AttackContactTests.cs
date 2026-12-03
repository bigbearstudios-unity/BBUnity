using System.Collections.Generic;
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
    /// The whole road of one blow, on scene objects: an attacker's mount is performed, its collider touches the target's hurtbox, the
    /// hit is built from the mount's action and lands on the target's health. Delivery through the pool is left out (it needs a pool
    /// service); the collider is placed by hand.
    /// </summary>
    public class AttackContactTests : StatisticTestBase {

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
            // The test's own rules, so it does not read the project's settings.
            _game.Session.Register(new CombatRelations());
        }

        private EntityDefinition OnTeam(string name) {
            var team = Made(ScriptableObject.CreateInstance<TeamDefinition>());
            team.name = name;
            Set(team, "_uniqueId", UniqueId.FromKey("test.team." + name));
            return Entity(new[] { new StatisticEntry(_health) }, new Team(team));
        }

        [TearDown]
        public void TearDown() {
            foreach (var made in _objects) { if (made != null) Object.DestroyImmediate(made); }
            _objects.Clear();
            _game.Dispose();
        }

        private GameObject Spawn(string name, System.Action<GameObject> configure) {
            var go = new GameObject(name);
            _objects.Add(go);
            go.SetActive(false);
            go.AddComponent<TestEntity>().SourceDefinition = _definition;
            configure(go);
            go.SetActive(true);
            return go;
        }

        private CombatActionDefinition Slash(float damage) {
            var magnitude = new FixedMagnitude();
            Set(magnitude, "_amount", damage);
            var entry = new DamageEntry();
            Set(entry, "_target", _health);
            Set(entry, "_damageValue", magnitude);
            var action = Made(ScriptableObject.CreateInstance<CombatActionDefinition>());
            action.name = "Slash";
            Set(action, "_uniqueId", UniqueId.FromKey("test.action.Slash"));
            action.AddTrait(new DealsDamage(entry));
            return action;
        }

        private static CombatActionMount Mount(string name, CombatActionDefinition action) {
            var mount = new CombatActionMount();
            Set(mount, "_name", name);
            Set(mount, "_action", action);
            return mount;
        }

        private GameObject Attacker(CombatActionDefinition action) {
            return Spawn("Attacker", go => {
                var controller = go.AddComponent<CombatActionController>();
                Set(controller, "_mounts", new List<CombatActionMount> { Mount("Slash", action) });
            });
        }

        private GameObject Target(out GameObject hurtbox) {
            GameObject box = null;
            var target = Spawn("Target", go => {
                go.AddComponent<DamageController>();
                box = new GameObject("Hurtbox");
                box.transform.SetParent(go.transform);
                box.AddComponent<CombatActionReceiver>();
            });
            hurtbox = box;
            return target;
        }

        private TestCombatActionCollider Collider(GameObject attacker, string mountName) {
            var go = new GameObject("Collider");
            _objects.Add(go);
            var collider = go.AddComponent<TestCombatActionCollider>();
            collider.SetAttackId(mountName);
            collider.SetSource(attacker);
            return collider;
        }

        [Test]
        public void A_mounts_collider_touching_a_hurtbox_damages_the_targets_health_by_the_actions_amount() {
            var attacker = Attacker(Slash(30f));
            var target = Target(out var hurtbox);
            var controller = attacker.GetComponent<CombatActionController>();

            Assert.That(controller.Perform(controller.FindMount("Slash")), Is.True);
            Collider(attacker, "Slash").Touch(hurtbox);

            Assert.That(target.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(70f));
        }

        [Test]
        public void One_collider_hits_the_same_target_only_once() {
            var attacker = Attacker(Slash(30f));
            var target = Target(out var hurtbox);
            var collider = Collider(attacker, "Slash");

            collider.Touch(hurtbox);
            collider.Touch(hurtbox);

            Assert.That(target.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(70f));
        }

        [Test]
        public void The_attacker_is_not_hurt_by_its_own_collider() {
            var attacker = Attacker(Slash(30f));
            var collider = Collider(attacker, "Slash");

            collider.Touch(attacker);

            Assert.That(attacker.GetComponent<CombatActionController>().ValueOf(_health), Is.EqualTo(100f));
        }

        [Test]
        public void The_hit_names_its_attacker_so_the_target_can_find_it() {
            var attacker = Attacker(Slash(30f));
            var target = Target(out _);
            var damage = target.GetComponent<DamageController>();
            HitInfo seen = default;
            damage.Receiver.Hit += hit => seen = hit;

            damage.Receive(attacker.GetComponent<CombatActionController>().CreateHit("Slash"));

            Assert.That(seen.Attacker.IsNull, Is.False);
            Assert.That(damage.AttackerOf(seen), Is.SameAs(attacker.transform));
        }

        [Test]
        public void A_collider_does_not_hurt_a_friend_while_friendly_fire_is_off() {
            _definition = OnTeam("Undead");
            var attacker = Attacker(Slash(30f));
            var target = Target(out var hurtbox);

            Collider(attacker, "Slash").Touch(hurtbox);

            Assert.That(target.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(100f));
        }

        [Test]
        public void Reduced_friendly_fire_lands_a_share_of_the_damage() {
            _game.Session.Register(new CombatRelations(null, FriendlyFireSetting.Reduced(0.5f)));
            _definition = OnTeam("Undead");
            var attacker = Attacker(Slash(30f));
            var target = Target(out var hurtbox);

            Collider(attacker, "Slash").Touch(hurtbox);

            Assert.That(target.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(85f));
        }

        [Test]
        public void A_collider_hurts_a_member_of_another_team() {
            _definition = OnTeam("Player");
            var attacker = Attacker(Slash(30f));
            _definition = OnTeam("Undead");
            var target = Target(out var hurtbox);

            Collider(attacker, "Slash").Touch(hurtbox);

            Assert.That(target.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(70f));
        }
    }
}
