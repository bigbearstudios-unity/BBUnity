using System.Collections.Generic;
using BBUnity.Combat.Reactions;
using BBUnity.Entities;
using BBUnity.Entities.Building;
using BBUnity.Identity;
using BBUnity.Magnitudes;
using BBUnity.Movement;
using BBUnity.Statistics;
using BBUnity.Statistics.Tests;
using BBUnity.Tags;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Combat.Tests {

    /// <summary>
    /// Knockback and the hit reaction table: the settings turn a hit into an impulse (direction, scaling, resistance), the table picks the
    /// row for a hit and for the tags it just gave the receiver, and on scene objects a landed hit pushes through the receiver's
    /// <see cref="IImpulseReceiver"/>, either by the receiver's profile or by the action's own outcome.
    /// </summary>
    public class KnockbackTests : StatisticTestBase {

        private sealed class TestEntity : Entity { }

        private sealed class StubBody : MonoBehaviour, IImpulseReceiver {
            public readonly List<Impulse> Received = new List<Impulse>();
            public bool IsForced => Received.Count > 0;
            public void AddImpulse(in Impulse impulse) { Received.Add(impulse); }
        }

        private TestGame _game;
        private ResourceStatisticDefinition _health;
        private ResourceStatisticDefinition _poise;
        private TagDefinition _flinched;
        private EntityDefinition _definition;
        private readonly List<GameObject> _objects = new List<GameObject>();

        [SetUp]
        public void SetUp() {
            _game = TestGame.Create();
            _flinched = Tag("Flinched");
            _health = Resource("Health", 100f);
            _poise = Resource("Poise", 1000f, new StatisticThresholds(new StatisticThreshold("Flinched", new AccumulatedChange(30f, 0f), new StatisticThresholdGrantTag(_flinched))));
            _definition = Entity(new[] { new StatisticEntry(_health), new StatisticEntry(_poise) });
            _game.Session.Register(new CombatRelations());
        }

        [TearDown]
        public void TearDown() {
            foreach (var made in _objects) { if (made != null) Object.DestroyImmediate(made); }
            _objects.Clear();
            _game.Dispose();
        }

        private static HitInfo Hit(params StatisticDamage[] damages) {
            return new HitInfo(damages);
        }

        private bool Build(KnockbackSettings settings, HitInfo hit, Vector2 receiver, Vector2? source, out Impulse impulse, StatisticState statistics = null, float facing = 1f, float scale = 1f) {
            return settings.TryBuild(hit, receiver, source, facing, statistics, scale, out impulse);
        }

        // ---- settings: direction ----

        [Test]
        public void Away_from_source_pushes_along_the_ground_to_the_side_the_attacker_was_on() {
            var settings = new KnockbackSettings(2f, 0.25f);

            Build(settings, Hit(), new Vector2(3f, 1f), new Vector2(0f, 0f), out var fromLeft);
            Build(settings, Hit(), new Vector2(-3f, 1f), new Vector2(0f, 0f), out var fromRight);

            Assert.That(fromLeft.Displacement, Is.EqualTo(new Vector2(2f, 0f)));
            Assert.That(fromRight.Displacement, Is.EqualTo(new Vector2(-2f, 0f)));
            Assert.That(fromLeft.Duration, Is.EqualTo(0.25f));
        }

        [Test]
        public void A_source_level_with_the_receiver_pushes_the_way_the_receiver_faces() {
            var settings = new KnockbackSettings(1f, 0.25f);

            Build(settings, Hit(), new Vector2(1f, 0f), new Vector2(1f, 0f), out var right, facing: 1f);
            Build(settings, Hit(), new Vector2(1f, 0f), new Vector2(1f, 0f), out var left, facing: -1f);

            Assert.That(right.Displacement.x, Is.EqualTo(1f));
            Assert.That(left.Displacement.x, Is.EqualTo(-1f));
        }

        [Test]
        public void Along_the_hit_pushes_along_the_line_from_the_source_and_up_is_a_launch_straight_up() {
            Build(new KnockbackSettings(2f, 0.25f, KnockbackDirection.AlongHit), Hit(), new Vector2(3f, 4f), Vector2.zero, out var along);
            Build(new KnockbackSettings(2f, 0.25f, KnockbackDirection.Up), Hit(), new Vector2(3f, 4f), Vector2.zero, out var up);

            Assert.That(along.Displacement.x, Is.EqualTo(1.2f).Within(0.001f));
            Assert.That(along.Displacement.y, Is.EqualTo(1.6f).Within(0.001f));
            Assert.That(up.Displacement, Is.EqualTo(new Vector2(0f, 2f)));
        }

        [Test]
        public void From_the_area_centre_pushes_away_from_the_contact_point() {
            var hit = Hit().WithPoint(new Vector3(0f, 0f, 0f));

            Build(new KnockbackSettings(1f, 0.25f, KnockbackDirection.FromAreaCentre), hit, new Vector2(-2f, 0f), new Vector2(10f, 0f), out var impulse);

            Assert.That(impulse.Displacement, Is.EqualTo(new Vector2(-1f, 0f)));
        }

        [Test]
        public void A_fixed_direction_ignores_who_hit_and_a_lift_pops_the_receiver_up() {
            var settings = new KnockbackSettings(1f, 0.25f, KnockbackDirection.Fixed, lift: 0.5f).WithFixedDirection(new Vector2(0f, -3f));

            Build(settings, Hit(), new Vector2(5f, 0f), new Vector2(0f, 0f), out var impulse);

            Assert.That(impulse.Displacement, Is.EqualTo(new Vector2(0f, -0.5f)));
        }

        [Test]
        public void No_distance_or_no_duration_or_no_share_gives_no_push() {
            Assert.That(Build(new KnockbackSettings(0f, 0.25f), Hit(), Vector2.right, Vector2.zero, out _), Is.False);
            Assert.That(Build(new KnockbackSettings(1f, 0f), Hit(), Vector2.right, Vector2.zero, out _), Is.False);
            Assert.That(Build(new KnockbackSettings(1f, 0.25f), Hit(), Vector2.right, Vector2.zero, out _, scale: 0f), Is.False);
        }

        // ---- settings: scaling and resistance ----

        [Test]
        public void The_distance_follows_the_damage_to_the_scaling_statistic_within_its_range() {
            var settings = new KnockbackSettings(1f, 0.25f).ScaledByDamage(_poise, 20f);

            Build(settings, Hit(new StatisticDamage(_poise, 20f)), Vector2.right, Vector2.zero, out var reference);
            Build(settings, Hit(new StatisticDamage(_poise, 100f)), Vector2.right, Vector2.zero, out var heavy);
            Build(settings, Hit(new StatisticDamage(_poise, 2f)), Vector2.right, Vector2.zero, out var light);
            Build(settings, Hit(new StatisticDamage(_health, 50f)), Vector2.right, Vector2.zero, out var other);

            Assert.That(reference.Displacement.x, Is.EqualTo(1f).Within(0.001f));
            Assert.That(heavy.Displacement.x, Is.EqualTo(1.5f).Within(0.001f), "clamped to the most");
            Assert.That(light.Displacement.x, Is.EqualTo(0.5f).Within(0.001f), "clamped to the least");
            Assert.That(other.Displacement.x, Is.EqualTo(0.5f).Within(0.001f), "damage to another statistic does not count");
        }

        [Test]
        public void A_resistance_shrinks_a_push_but_not_a_launch() {
            var resistance = Value("KnockbackResistance", 0.75f);
            var model = Model(_game, resistance);

            Build(new KnockbackSettings(4f, 0.25f).ResistedBy(resistance), Hit(), Vector2.right, Vector2.zero, out var pushed, model.Statistics);
            Build(new KnockbackSettings(4f, 0.25f, mode: ImpulseMode.Launch).ResistedBy(resistance), Hit(), Vector2.right, Vector2.zero, out var launched, model.Statistics);

            Assert.That(pushed.Displacement.x, Is.EqualTo(1f).Within(0.001f));
            Assert.That(launched.Displacement.x, Is.EqualTo(4f).Within(0.001f));
        }

        [Test]
        public void A_receiver_that_resists_fully_is_not_pushed_and_one_without_the_statistic_is_pushed_fully() {
            var resistance = Value("KnockbackResistance", 1f);
            var other = Value("Other", 0f);
            var full = Model(_game, resistance);
            var none = Model(_game, other);
            var settings = new KnockbackSettings(2f, 0.25f).ResistedBy(resistance);

            Assert.That(Build(settings, Hit(), Vector2.right, Vector2.zero, out _, full.Statistics), Is.False);
            Assert.That(Build(settings, Hit(), Vector2.right, Vector2.zero, out var impulse, none.Statistics), Is.True);
            Assert.That(impulse.Displacement.x, Is.EqualTo(2f));
        }

        [Test]
        public void An_impulse_follows_the_cubic_ease_out_when_it_has_no_curve_and_its_curve_when_it_has_one() {
            var easeOut = new Impulse(Vector2.right, 1f);
            var linear = new Impulse(Vector2.right, 1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));

            Assert.That(easeOut.Progress(0f), Is.EqualTo(0f));
            Assert.That(easeOut.Progress(0.5f), Is.EqualTo(0.875f).Within(0.0001f));
            Assert.That(easeOut.Progress(1f), Is.EqualTo(1f));
            Assert.That(linear.Progress(0.5f), Is.EqualTo(0.5f).Within(0.0001f));
        }

        // ---- the table ----

        private static TagSet Set(params TagDefinition[] tags) { return TagSet.Of(tags); }

        [Test]
        public void The_most_specific_matching_row_pushes_and_a_row_asking_for_a_gained_tag_needs_it() {
            var heavy = Tag("Heavy");
            var general = new HitReaction(new KnockbackSettings(1f, 0.25f));
            var flinch = new HitReaction(new KnockbackSettings(2f, 0.25f), gained: Set(_flinched));
            var heavyFlinch = new HitReaction(new KnockbackSettings(3f, 0.25f), TagQuery.MustHave(heavy), gained: Set(_flinched));
            var table = new HitReactionTable().Add(general).Add(flinch).Add(heavyFlinch);
            var none = new List<TagDefinition>();
            var gained = new List<TagDefinition> { _flinched };

            Assert.That(table.Resolve(none, none, none), Is.SameAs(general));
            Assert.That(table.Resolve(none, none, gained), Is.SameAs(flinch));
            Assert.That(table.Resolve(new List<TagDefinition> { heavy }, none, gained), Is.SameAs(heavyFlinch));
            Assert.That(table.Resolve(new List<TagDefinition> { heavy }, none, none), Is.SameAs(general));
        }

        [Test]
        public void A_receiver_condition_such_as_not_staggered_keeps_a_row_from_matching() {
            var staggered = Tag("Staggered");
            var row = new HitReaction(new KnockbackSettings(1f, 0.25f), receiver: new TagQuery(default, default, Set(staggered)), gained: Set(_flinched));
            var table = new HitReactionTable().Add(row);
            var gained = new List<TagDefinition> { _flinched };

            Assert.That(table.Resolve(new List<TagDefinition>(), new List<TagDefinition>(), gained), Is.SameAs(row));
            Assert.That(table.Resolve(new List<TagDefinition>(), new List<TagDefinition> { staggered }, gained), Is.Null);
        }

        [Test]
        public void A_scale_of_zero_is_a_receiver_that_takes_no_push() {
            var statue = new HitReaction(new KnockbackSettings(1f, 0.25f), scale: 0f);

            Assert.That(Build(statue.Knockback, Hit(), Vector2.right, Vector2.zero, out _, scale: statue.Scale), Is.False);
        }

        // ---- the damage result notes the tags a hit gave ----

        [Test]
        public void A_hit_that_breaks_poise_notes_the_flinch_it_gave_on_its_result() {
            var model = Model(_game, _health, _poise);

            var light = model.Damage.Receive(Hit(new StatisticDamage(_poise, 10f)));
            var heavy = model.Damage.Receive(Hit(new StatisticDamage(_poise, 40f)));

            Assert.That(light.TagsAdded, Is.Empty);
            Assert.That(heavy.TagsAdded, Does.Contain(_flinched));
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

        private CombatActionDefinition Slash(float health, float poise, params BBUnity.Conditions.Outcome[] outcomes) {
            var entries = new List<DamageEntry>();
            foreach (var pair in new[] { (_health, health), (_poise, poise) }) {
                var magnitude = new FixedMagnitude();
                Set(magnitude, "_amount", pair.Item2);
                var entry = new DamageEntry();
                Set(entry, "_target", pair.Item1);
                Set(entry, "_damageValue", magnitude);
                entries.Add(entry);
            }
            var action = Made(ScriptableObject.CreateInstance<CombatActionDefinition>());
            action.name = "Slash";
            Set(action, "_uniqueId", UniqueId.FromKey("test.action.Slash"));
            action.AddTrait(new DealsDamage(entries.ToArray()));
            if (outcomes.Length > 0) action.AddTrait(new OnHitOutcomes(outcomes));
            return action;
        }

        private GameObject Attacker(CombatActionDefinition action, Vector2 position, bool withBody = false) {
            return Spawn("Attacker", position, go => {
                var controller = go.AddComponent<CombatActionController>();
                var mount = new CombatActionMount();
                Set(mount, "_name", "Slash");
                Set(mount, "_action", action);
                Set(controller, "_mounts", new List<CombatActionMount> { mount });
                if (withBody) go.AddComponent<StubBody>();
            });
        }

        private GameObject Target(Vector2 position, HitReactionTable reactions) {
            return Spawn("Target", position, go => {
                var damage = go.AddComponent<DamageController>();
                var profile = Made(ScriptableObject.CreateInstance<DamageProfileDefinition>());
                foreach (var row in reactions.Reactions) profile.Reactions.Add(row);
                Set(damage, "_profile", profile);
                go.AddComponent<StubBody>();
            });
        }

        private static HitInfo From(GameObject attacker) {
            return attacker.GetComponent<CombatActionController>().CreateHit("Slash");
        }

        [Test]
        public void A_flinching_hit_pushes_the_target_away_from_the_attacker_through_its_profile() {
            var table = new HitReactionTable().Add(new HitReaction(new KnockbackSettings(2f, 0.25f).ScaledByDamage(_poise, 20f), gained: Set(_flinched)));
            var attacker = Attacker(Slash(10f, 40f), new Vector2(0f, 0f));
            var target = Target(new Vector2(3f, 0f), table);

            target.GetComponent<DamageController>().Receive(From(attacker));

            var body = target.GetComponent<StubBody>();
            Assert.That(body.Received.Count, Is.EqualTo(1));
            Assert.That(body.Received[0].Displacement.x, Is.EqualTo(3f).Within(0.001f), "2 units, scaled 1.5 for the heavy poise damage");
        }

        [Test]
        public void A_hit_that_does_not_flinch_does_not_push_a_row_that_asks_for_the_flinch() {
            var table = new HitReactionTable().Add(new HitReaction(new KnockbackSettings(2f, 0.25f), gained: Set(_flinched)));
            var attacker = Attacker(Slash(10f, 10f), new Vector2(0f, 0f));
            var target = Target(new Vector2(3f, 0f), table);

            target.GetComponent<DamageController>().Receive(From(attacker));

            Assert.That(target.GetComponent<StubBody>().Received, Is.Empty);
        }

        [Test]
        public void An_intercepted_hit_and_damage_over_time_push_nothing() {
            var table = new HitReactionTable().Add(new HitReaction(new KnockbackSettings(2f, 0.25f)));
            var attacker = Attacker(Slash(10f, 10f), new Vector2(0f, 0f));
            var target = Target(new Vector2(3f, 0f), table);
            var damage = target.GetComponent<DamageController>();
            var poison = new HitInfo(new[] { new StatisticDamage(_health, 5f) }, isIndirect: true);

            damage.Receive(poison);

            Assert.That(target.GetComponent<StubBody>().Received, Is.Empty);
            damage.Receive(From(attacker));
            Assert.That(target.GetComponent<StubBody>().Received.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_knockback_outcome_on_the_action_pushes_the_target_and_a_recoil_outcome_pushes_the_attacker() {
            var push = new KnockbackOutcome(new KnockbackSettings(2f, 0.25f));
            var recoil = new KnockbackOutcome(new KnockbackSettings(1f, 0.25f), KnockbackTarget.Attacker);
            var attacker = Attacker(Slash(10f, 10f, push, recoil), new Vector2(0f, 0f), withBody: true);
            var target = Target(new Vector2(3f, 0f), new HitReactionTable());

            target.GetComponent<DamageController>().Receive(From(attacker));

            Assert.That(target.GetComponent<StubBody>().Received[0].Displacement.x, Is.EqualTo(2f));
            Assert.That(attacker.GetComponent<StubBody>().Received[0].Displacement.x, Is.EqualTo(-1f), "the attacker is pushed back away from the target");
        }

        [Test]
        public void A_target_with_no_body_is_not_pushed_and_nothing_fails() {
            var attacker = Attacker(Slash(10f, 10f, new KnockbackOutcome(new KnockbackSettings(2f, 0.25f))), new Vector2(0f, 0f));
            var target = Spawn("Target", new Vector2(3f, 0f), go => go.AddComponent<DamageController>());

            Assert.DoesNotThrow(() => target.GetComponent<DamageController>().Receive(From(attacker)));
            Assert.That(target.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(90f));
        }

        [Test]
        public void A_push_is_announced_on_the_bus() {
            var seen = new List<KnockbackApplied>();
            _game.Root.Events.Subscribe<KnockbackApplied>(_game.Root.Lifetime, seen.Add);
            var attacker = Attacker(Slash(10f, 10f, new KnockbackOutcome(new KnockbackSettings(2f, 0.25f))), new Vector2(0f, 0f));
            var target = Target(new Vector2(3f, 0f), new HitReactionTable());

            target.GetComponent<DamageController>().Receive(From(attacker));

            Assert.That(seen.Count, Is.EqualTo(1));
            Assert.That(seen[0].Displacement.x, Is.EqualTo(2f));
        }
    }
}
