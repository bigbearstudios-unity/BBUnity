using System.Collections.Generic;
using BBUnity.Combat.Delivery;
using BBUnity.Combat.Targeting;
using BBUnity.Entities;
using BBUnity.Entities.Building;
using BBUnity.Identity;
using BBUnity.Magnitudes;
using BBUnity.Statistics;
using BBUnity.Statistics.Tests;
using BBUnity.Tags;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Combat.Tests {

    /// <summary>
    /// Targeting: each selector on a list of candidates, the candidate search (relations, range, cover, perception), each mode (aim only, aim assist,
    /// automatic, lock-on) with the target events, the controller on the tick, and a hitscan aimed by a controller.
    /// </summary>
    public class TargetingTests : StatisticTestBase {

        private sealed class TestEntity : Entity { }

        private sealed class TestAim : MonoBehaviour, IAimSource {
            public Vector2 Value = Vector2.right;
            public bool TryGetAim(out Vector2 aim) { aim = Value; return true; }
        }

        private sealed class TestVisibility : MonoBehaviour, ICandidateVisibility {
            public readonly HashSet<EntityModel> Hidden = new HashSet<EntityModel>();
            public bool CanSee(EntityModel seeker, EntityModel candidate) { return !Hidden.Contains(candidate); }
        }

        private sealed class TestThreat : IThreatSource {
            public readonly Dictionary<EntityModel, float> Values = new Dictionary<EntityModel, float>();
            public float ThreatOf(EntityModel target) { return Values.TryGetValue(target, out var value) ? value : 0f; }
        }

        private TestGame _game;
        private ResourceStatisticDefinition _health;
        private TeamDefinition _player;
        private TeamDefinition _undead;
        private EntityDefinition _playerEntity;
        private EntityDefinition _undeadEntity;
        private readonly List<GameObject> _objects = new List<GameObject>();
        private readonly List<TargetCandidate> _candidates = new List<TargetCandidate>();

        [SetUp]
        public void SetUp() {
            _game = TestGame.Create();
            _health = Resource("Health", 100f);
            _player = Team("Player");
            _undead = Team("Undead");
            _playerEntity = Entity(new[] { new StatisticEntry(_health) }, new Composition.Trait[] { new Team(_player) });
            _undeadEntity = Entity(new[] { new StatisticEntry(_health) }, new Composition.Trait[] { new Team(_undead) });
            _game.Session.Register(new CombatRelations());
        }

        [TearDown]
        public void TearDown() {
            foreach (var made in _objects) { if (made != null) Object.DestroyImmediate(made); }
            _objects.Clear();
            _game.Dispose();
        }

        private TeamDefinition Team(string name) {
            var team = Made(ScriptableObject.CreateInstance<TeamDefinition>());
            team.name = name;
            Set(team, "_uniqueId", UniqueId.FromKey("test.team." + name));
            return team;
        }

        private GameObject Spawn(string name, Vector2 position, EntityDefinition definition, System.Action<GameObject> configure = null) {
            var go = new GameObject(name);
            _objects.Add(go);
            go.transform.position = position;
            go.SetActive(false);
            go.AddComponent<TestEntity>().SourceDefinition = definition;
            if (configure != null) configure(go);
            go.SetActive(true);
            return go;
        }

        private GameObject Enemy(Vector2 position) {
            return Spawn("Enemy", position, _undeadEntity, go => {
                go.AddComponent<DamageController>();
                var box = new GameObject("Hurtbox");
                box.transform.SetParent(go.transform);
                box.transform.position = position;
                box.AddComponent<CombatActionReceiver>();
                _game.Spatial.Add(box, position, 0.5f);
            });
        }

        private GameObject Friend(Vector2 position) {
            return Spawn("Friend", position, _playerEntity, go => {
                go.AddComponent<DamageController>();
                var box = new GameObject("Hurtbox");
                box.transform.SetParent(go.transform);
                box.transform.position = position;
                box.AddComponent<CombatActionReceiver>();
                _game.Spatial.Add(box, position, 0.5f);
            });
        }

        private GameObject Seeker(Vector2 position) {
            return Spawn("Seeker", position, _playerEntity, go => go.AddComponent<DamageController>());
        }

        private static EntityModel ModelOf(GameObject go) { return go.GetComponent<Entity>().Model; }

        private TargetingContext Context(GameObject seeker, Vector2 aim, float range = 20f) {
            return new TargetingContext {
                Self = ModelOf(seeker),
                Origin = seeker.transform.position,
                Aim = aim.normalized,
                AcquireRange = range,
                Random = _game.Session.Random.Stream("combat")
            };
        }

        // The candidates for these objects, from the seeker's point of view, in the order they are given (nearest first is the caller's job).
        private List<TargetCandidate> Candidates(TargetingContext context, params GameObject[] objects) {
            var list = new List<TargetCandidate>();
            foreach (var go in objects) {
                Vector2 position = go.transform.position;
                list.Add(new TargetCandidate(ModelOf(go), position, Vector2.Distance(context.Origin, position), TargetingContext.AngleBetween(context.Aim, context.Origin, position), Relation.Hostile));
            }
            return list;
        }

        private static TargetingDefinition Definition(TargetingMode mode, TargetSelector selector = null, CandidateFilter filter = null, float interval = 0.1f) {
            var definition = ScriptableObject.CreateInstance<TargetingDefinition>();
            Set(definition, "_mode", mode);
            if (selector != null) Set(definition, "_selector", selector);
            if (filter != null) Set(definition, "_filter", filter);
            Set(definition, "_searchInterval", interval);
            return definition;
        }

        private TargetingDefinition Defined(TargetingMode mode, TargetSelector selector = null, CandidateFilter filter = null) {
            return Made(Definition(mode, selector, filter));
        }

        // ---- selectors ----

        [Test]
        public void Nearest_picks_the_closest_and_nearest_to_aim_the_smallest_angle() {
            var seeker = Seeker(Vector2.zero);
            var close = Enemy(new Vector2(0f, 2f));
            var far = Enemy(new Vector2(8f, 0.5f));
            var context = Context(seeker, Vector2.right);
            var candidates = Candidates(context, close, far);

            Assert.That(new Nearest().Choose(context, candidates), Is.EqualTo(0));
            Assert.That(new NearestToAim().Choose(context, candidates), Is.EqualTo(1));
        }

        [Test]
        public void In_cone_rules_out_what_is_outside_and_takes_the_nearest_inside() {
            var seeker = Seeker(Vector2.zero);
            var behind = Enemy(new Vector2(-1f, 0f));
            var inside = Enemy(new Vector2(6f, 1f));
            var alsoInside = Enemy(new Vector2(3f, 0.5f));
            var context = Context(seeker, Vector2.right);
            var candidates = Candidates(context, behind, inside, alsoInside);

            Assert.That(new InCone(30f).Choose(context, candidates), Is.EqualTo(2));
            Assert.That(new InCone(5f).Choose(context, Candidates(context, behind)), Is.EqualTo(-1));
        }

        [Test]
        public void Lowest_statistic_takes_the_weakest_by_share_and_rules_out_entities_without_it() {
            var seeker = Seeker(Vector2.zero);
            var healthy = Enemy(new Vector2(2f, 0f));
            var wounded = Enemy(new Vector2(5f, 0f));
            ModelOf(wounded).Statistics.Get(_health).Damage(70f);
            var context = Context(seeker, Vector2.right);

            Assert.That(new LowestStatistic(_health).Choose(context, Candidates(context, healthy, wounded)), Is.EqualTo(1));
            Assert.That(new LowestStatistic(Resource("Mana", 10f)).Choose(context, Candidates(context, healthy, wounded)), Is.EqualTo(-1));
        }

        [Test]
        public void By_tag_prefers_the_earlier_tag_and_rules_out_untagged() {
            var first = Made(ScriptableObject.CreateInstance<TagDefinition>());
            first.name = "Boss";
            Set(first, "_uniqueId", UniqueId.FromKey("test.tag.Boss"));
            var second = Made(ScriptableObject.CreateInstance<TagDefinition>());
            second.name = "Minion";
            Set(second, "_uniqueId", UniqueId.FromKey("test.tag.Minion"));

            var seeker = Seeker(Vector2.zero);
            var minion = Enemy(new Vector2(2f, 0f));
            var boss = Enemy(new Vector2(9f, 0f));
            var plain = Enemy(new Vector2(1f, 0f));
            ModelOf(minion).Tags.Add(second, UniqueId.FromKey("test.source"));
            ModelOf(boss).Tags.Add(first, UniqueId.FromKey("test.source"));
            var context = Context(seeker, Vector2.right);
            var candidates = Candidates(context, plain, minion, boss);

            Assert.That(new ByTag(first, second).Choose(context, candidates), Is.EqualTo(2), "the boss, though it is furthest");
            Assert.That(new ByTag(second).Choose(context, candidates), Is.EqualTo(1));
            Assert.That(new ByTag(Made(ScriptableObject.CreateInstance<TagDefinition>())).Choose(context, candidates), Is.EqualTo(-1));
        }

        [Test]
        public void A_composite_filters_by_all_and_breaks_ties_with_the_next() {
            var seeker = Seeker(Vector2.zero);
            var a = Enemy(new Vector2(4f, 0f));
            var b = Enemy(new Vector2(2f, 0f));
            var c = Enemy(new Vector2(-3f, 0f));
            ModelOf(a).Statistics.Get(_health).Damage(50f);
            ModelOf(b).Statistics.Get(_health).Damage(50f);
            ModelOf(c).Statistics.Get(_health).Damage(90f);
            var context = Context(seeker, Vector2.right);
            var candidates = Candidates(context, a, b, c);

            var selector = new CompositeSelector(new InCone(45f), new LowestStatistic(_health), new Nearest());
            Assert.That(selector.Choose(context, candidates), Is.EqualTo(1), "c is behind; a and b tie on health, b is nearer");
        }

        [Test]
        public void A_tie_goes_to_the_nearer_then_the_lower_id_and_always_the_same_way() {
            var seeker = Seeker(Vector2.zero);
            var left = Enemy(new Vector2(-4f, 0f));
            var right = Enemy(new Vector2(4f, 0f));
            var context = Context(seeker, Vector2.right);
            var forward = Candidates(context, left, right);
            var backward = Candidates(context, right, left);

            var one = new Nearest().Choose(context, forward);
            var other = new Nearest().Choose(context, backward);
            Assert.That(forward[one].Model, Is.EqualTo(backward[other].Model), "the order they were listed in does not matter");
            Assert.That(new Nearest().Choose(context, forward), Is.EqualTo(one));
        }

        [Test]
        public void Highest_threat_reads_the_table_and_falls_back_to_the_nearest() {
            var seeker = Seeker(Vector2.zero);
            var near = Enemy(new Vector2(2f, 0f));
            var angry = Enemy(new Vector2(7f, 0f));
            var context = Context(seeker, Vector2.right);
            var candidates = Candidates(context, near, angry);

            Assert.That(new HighestThreat().Choose(context, candidates), Is.EqualTo(0), "no table: the nearest");
            var threat = new TestThreat();
            threat.Values[ModelOf(angry)] = 50f;
            context.Threat = threat;
            Assert.That(new HighestThreat().Choose(context, candidates), Is.EqualTo(1));
        }

        [Test]
        public void A_random_pick_comes_from_the_combat_stream_and_repeats_from_the_same_state() {
            var seeker = Seeker(Vector2.zero);
            var objects = new[] { Enemy(new Vector2(1f, 0f)), Enemy(new Vector2(2f, 0f)), Enemy(new Vector2(3f, 0f)), Enemy(new Vector2(4f, 0f)) };
            var context = Context(seeker, Vector2.right);
            var candidates = Candidates(context, objects);

            var state = context.Random.State;
            var first = new RandomPick().Choose(context, candidates);
            _game.Session.Random.LoadStreams(new[] { new RandomStreamState { Name = "combat", State = state } });
            Assert.That(new RandomPick().Choose(context, candidates), Is.EqualTo(first));
            Assert.That(context.Random.State, Is.Not.EqualTo(state), "it consumed the stream");
        }

        // ---- the search ----

        private List<TargetCandidate> Gather(GameObject seeker, CandidateFilter filter, ICandidateVisibility visibility = null, TargetGatherer gatherer = null, float? range = null) {
            var context = Context(seeker, Vector2.right);
            var results = new List<TargetCandidate>();
            (gatherer ?? new TargetGatherer()).Gather(_game.Session, context, filter, range ?? filter.Range, visibility, results);
            return results;
        }

        [Test]
        public void A_search_finds_what_the_filters_relations_allow_nearest_first() {
            var seeker = Seeker(Vector2.zero);
            var farEnemy = Enemy(new Vector2(6f, 0f));
            var nearEnemy = Enemy(new Vector2(3f, 0f));
            var friend = Friend(new Vector2(2f, 0f));

            var hostile = Gather(seeker, new CandidateFilter(TargetRelations.Hostile, 10f));
            Assert.That(hostile.ConvertAll(c => c.Model), Is.EqualTo(new[] { ModelOf(nearEnemy), ModelOf(farEnemy) }));

            var friendly = Gather(seeker, new CandidateFilter(TargetRelations.Friendly, 10f));
            Assert.That(friendly.ConvertAll(c => c.Model), Is.EqualTo(new[] { ModelOf(friend) }));
            Assert.That(friendly[0].Relation, Is.EqualTo(Relation.Friendly));
        }

        [Test]
        public void A_search_stops_at_the_range_and_skips_the_dead() {
            var seeker = Seeker(Vector2.zero);
            Enemy(new Vector2(12f, 0f));
            var dying = Enemy(new Vector2(3f, 0f));
            var alive = Enemy(new Vector2(4f, 0f));
            ModelOf(dying).Destroy();

            var found = Gather(seeker, new CandidateFilter(TargetRelations.Hostile, 8f));

            Assert.That(found.ConvertAll(c => c.Model), Is.EqualTo(new[] { ModelOf(alive) }));
        }

        [Test]
        public void Cover_hides_a_candidate_when_the_filter_asks_for_a_view_and_the_search_says_so() {
            var seeker = Seeker(Vector2.zero);
            var hidden = Enemy(new Vector2(8f, 0f));
            var wall = new GameObject("Wall") { layer = 8 };
            _objects.Add(wall);
            _game.Spatial.Add(wall, new Vector3(4f, 0f, 0f), 0.5f);
            var gatherer = new TargetGatherer();

            var blind = Gather(seeker, new CandidateFilter(TargetRelations.Hostile, 12f), null, gatherer);
            var seen = Gather(seeker, new CandidateFilter(TargetRelations.Hostile, 12f, true, 1 << 8), null, gatherer);

            Assert.That(blind.Count, Is.EqualTo(1));
            Assert.That(seen.Count, Is.EqualTo(0));
            Assert.That(gatherer.Blocked, Contains.Item(ModelOf(hidden)));
        }

        [Test]
        public void What_the_seeker_cannot_perceive_is_not_a_candidate() {
            var seeker = Seeker(Vector2.zero);
            var visible = Enemy(new Vector2(3f, 0f));
            var cloaked = Enemy(new Vector2(2f, 0f));
            var perception = seeker.AddComponent<TestVisibility>();
            perception.Hidden.Add(ModelOf(cloaked));

            var found = Gather(seeker, new CandidateFilter(TargetRelations.Hostile, 10f), perception);

            Assert.That(found.ConvertAll(c => c.Model), Is.EqualTo(new[] { ModelOf(visible) }));
        }

        // ---- the modes ----

        private CombatTarget Run(TargetingResolver resolver, GameObject seeker, Vector2 aim, params GameObject[] objects) {
            var context = Context(seeker, aim, resolver.Definition.Filter.Range);
            var candidates = new List<TargetCandidate>(Candidates(context, objects));
            candidates.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            return resolver.Update(context, candidates, _game.Session.Identities);
        }

        [Test]
        public void Aim_only_has_no_target_and_keeps_the_aim() {
            var seeker = Seeker(Vector2.zero);
            var enemy = Enemy(new Vector2(4f, 0f));
            var resolver = new TargetingResolver(Defined(new AimOnly()));

            var target = Run(resolver, seeker, new Vector2(1f, 1f), enemy);

            Assert.That(target.HasTarget, Is.False);
            Assert.That(target.Aim.x, Is.EqualTo(Vector2.one.normalized.x).Within(0.001f));
        }

        [Test]
        public void Aim_assist_bends_the_aim_toward_the_best_candidate_by_the_strength_up_to_the_maximum() {
            var seeker = Seeker(Vector2.zero);
            var enemy = Enemy(new Vector2(10f, 4f));   // about 21.8 degrees up from the aim
            var wide = new AimAssist(40f, 0.5f, 30f);
            var capped = new AimAssist(40f, 1f, 5f);

            var half = Run(new TargetingResolver(Defined(wide, new NearestToAim())), seeker, Vector2.right, enemy);
            var most = Run(new TargetingResolver(Defined(capped, new NearestToAim())), seeker, Vector2.right, enemy);

            Assert.That(half.HasEntity, Is.True);
            Assert.That(Vector2.SignedAngle(Vector2.right, half.Aim), Is.EqualTo(10.9f).Within(0.2f), "half of 21.8");
            Assert.That(Vector2.SignedAngle(Vector2.right, most.Aim), Is.EqualTo(5f).Within(0.01f), "capped");
        }

        [Test]
        public void Aim_assist_ignores_what_is_outside_its_cone_and_the_accessibility_scale_can_switch_it_off() {
            var seeker = Seeker(Vector2.zero);
            var off = Enemy(new Vector2(2f, 8f));
            var near = Enemy(new Vector2(10f, 2f));
            var resolver = new TargetingResolver(Defined(new AimAssist(25f, 1f, 30f), new NearestToAim()));

            var inCone = Run(resolver, seeker, Vector2.right, off, near);
            Assert.That(ModelOfTarget(inCone), Is.EqualTo(ModelOf(near)));

            var context = Context(seeker, Vector2.right);
            context.AssistScale = 0f;
            var aim = new AimAssist(25f, 1f, 30f).ShapeAim(context, true, new Vector2(10f, 2f));
            Assert.That(Vector2.SignedAngle(Vector2.right, aim), Is.EqualTo(0f).Within(0.001f));
        }

        // The stub spatial query keeps its own positions, so a moved enemy is told to it as well.
        private void Move(GameObject enemy, Vector2 position) {
            var box = enemy.transform.Find("Hurtbox").gameObject;
            enemy.transform.position = position;
            box.transform.position = position;
            _game.Spatial.Clear();
            _game.Spatial.Add(box, position, 0.5f);
        }

        private EntityModel ModelOfTarget(CombatTarget target) {
            EntityModel model;
            Assert.That(target.Entity.TryGet(_game.Session.Identities, out model), Is.True);
            return model;
        }

        [Test]
        public void Aim_assist_keeps_a_candidate_a_little_outside_the_cone_and_then_lets_go() {
            var seeker = Seeker(Vector2.zero);
            var enemy = Enemy(new Vector2(10f, 3f));    // 16.7 degrees
            var resolver = new TargetingResolver(Defined(new AimAssist(20f, 1f, 30f, 10f), new NearestToAim()));

            Assert.That(Run(resolver, seeker, Vector2.right, enemy).HasEntity, Is.True);
            Assert.That(Run(resolver, seeker, new Vector2(1f, -0.146f), enemy).HasEntity, Is.True, "25 degrees off, past the cone but within the stickiness");
            Assert.That(Run(resolver, seeker, new Vector2(1f, -2f), enemy).HasEntity, Is.False, "far outside even with the stickiness");
        }

        [Test]
        public void Automatic_holds_its_target_while_it_is_valid_and_switches_when_that_is_off() {
            var seeker = Seeker(Vector2.zero);
            var first = Enemy(new Vector2(3f, 0f));
            var closer = Enemy(new Vector2(1f, 0f));
            var keeps = new TargetingResolver(Defined(new Automatic(true), new Nearest()));
            var switches = new TargetingResolver(Defined(new Automatic(false), new Nearest()));

            Run(keeps, seeker, Vector2.right, first);
            Run(switches, seeker, Vector2.right, first);
            var kept = Run(keeps, seeker, Vector2.right, first, closer);
            var moved = Run(switches, seeker, Vector2.right, first, closer);

            Assert.That(ModelOfTarget(kept), Is.EqualTo(ModelOf(first)));
            Assert.That(ModelOfTarget(moved), Is.EqualTo(ModelOf(closer)));
            Assert.That(switches.Change, Is.EqualTo(TargetingChange.Changed));
        }

        [Test]
        public void Automatic_points_the_aim_at_its_target() {
            var seeker = Seeker(Vector2.zero);
            var enemy = Enemy(new Vector2(0f, 5f));
            var resolver = new TargetingResolver(Defined(new Automatic(), new Nearest()));

            var target = Run(resolver, seeker, Vector2.right, enemy);

            Assert.That(target.Aim.y, Is.EqualTo(1f).Within(0.001f));
            Assert.That(resolver.Change, Is.EqualTo(TargetingChange.Acquired));
        }

        [Test]
        public void A_target_that_leaves_every_candidate_list_is_lost_with_the_reason() {
            var seeker = Seeker(Vector2.zero);
            var enemy = Enemy(new Vector2(3f, 0f));
            var resolver = new TargetingResolver(Defined(new Automatic(), new Nearest(), new CandidateFilter(TargetRelations.Hostile, 8f)));
            Run(resolver, seeker, Vector2.right, enemy);

            enemy.transform.position = new Vector2(30f, 0f);
            Run(resolver, seeker, Vector2.right);
            Assert.That(resolver.Change, Is.EqualTo(TargetingChange.Lost));
            Assert.That(resolver.LostReason, Is.EqualTo(TargetLostReason.OutOfRange));

            enemy.transform.position = new Vector2(3f, 0f);
            Run(resolver, seeker, Vector2.right, enemy);
            ModelOf(enemy).Destroy();
            Run(resolver, seeker, Vector2.right);
            Assert.That(resolver.LostReason, Is.EqualTo(TargetLostReason.Died));
            Assert.That(resolver.Current.HasTarget, Is.False);
        }

        [Test]
        public void A_lock_on_waits_to_be_asked_then_cycles_through_the_candidates_and_wraps() {
            var seeker = Seeker(Vector2.zero);
            var a = Enemy(new Vector2(2f, 0f));
            var b = Enemy(new Vector2(4f, 0f));
            var c = Enemy(new Vector2(6f, 0f));
            var resolver = new TargetingResolver(Defined(new LockOn(20f), new Nearest(), new CandidateFilter(TargetRelations.Hostile, 10f)));

            Assert.That(Run(resolver, seeker, Vector2.right, a, b, c).HasTarget, Is.False, "no auto acquire");

            resolver.RequestCycle(1);
            Assert.That(ModelOfTarget(Run(resolver, seeker, Vector2.right, a, b, c)), Is.EqualTo(ModelOf(a)));
            resolver.RequestCycle(1);
            Assert.That(ModelOfTarget(Run(resolver, seeker, Vector2.right, a, b, c)), Is.EqualTo(ModelOf(b)));
            resolver.RequestCycle(1);
            Assert.That(ModelOfTarget(Run(resolver, seeker, Vector2.right, a, b, c)), Is.EqualTo(ModelOf(c)));
            resolver.RequestCycle(1);
            Assert.That(ModelOfTarget(Run(resolver, seeker, Vector2.right, a, b, c)), Is.EqualTo(ModelOf(a)), "wraps");
            resolver.RequestCycle(-1);
            Assert.That(ModelOfTarget(Run(resolver, seeker, Vector2.right, a, b, c)), Is.EqualTo(ModelOf(c)), "and back");
        }

        [Test]
        public void A_lock_on_holds_past_the_acquire_range_up_to_the_break_distance_and_then_breaks() {
            var seeker = Seeker(Vector2.zero);
            var enemy = Enemy(new Vector2(4f, 0f));
            var resolver = new TargetingResolver(Defined(new LockOn(15f), new Nearest(), new CandidateFilter(TargetRelations.Hostile, 8f)));
            resolver.RequestCycle(1);
            Run(resolver, seeker, Vector2.right, enemy);
            Assert.That(resolver.Current.HasEntity, Is.True);

            enemy.transform.position = new Vector2(12f, 0f);
            Run(resolver, seeker, Vector2.right, enemy);
            Assert.That(resolver.Current.HasEntity, Is.True, "past 8, inside 15");

            enemy.transform.position = new Vector2(20f, 0f);
            Run(resolver, seeker, Vector2.right);
            Assert.That(resolver.LostReason, Is.EqualTo(TargetLostReason.OutOfRange));
        }

        [Test]
        public void Releasing_a_lock_lets_go_and_an_auto_acquiring_lock_does_not_take_it_back_until_asked() {
            var seeker = Seeker(Vector2.zero);
            var enemy = Enemy(new Vector2(4f, 0f));
            var resolver = new TargetingResolver(Defined(new LockOn(15f, true), new Nearest(), new CandidateFilter(TargetRelations.Hostile, 8f)));
            Run(resolver, seeker, Vector2.right, enemy);
            Assert.That(resolver.Current.HasEntity, Is.True, "auto acquire");

            resolver.RequestRelease();
            Run(resolver, seeker, Vector2.right, enemy);
            Assert.That(resolver.Change, Is.EqualTo(TargetingChange.Lost));
            Assert.That(resolver.LostReason, Is.EqualTo(TargetLostReason.Released));

            Run(resolver, seeker, Vector2.right, enemy);
            Assert.That(resolver.Current.HasTarget, Is.False, "stays let go");

            resolver.RequestCycle(1);
            Run(resolver, seeker, Vector2.right, enemy);
            Assert.That(resolver.Current.HasEntity, Is.True);
        }

        // ---- the controller ----

        private TargetingController Controlled(GameObject go, TargetingDefinition definition) {
            var controller = go.AddComponent<TargetingController>();
            controller.Definition = definition;
            return controller;
        }

        [Test]
        public void The_controller_searches_on_the_tick_and_publishes_the_target_events() {
            var seeker = Seeker(Vector2.zero);
            var controller = Controlled(seeker, Defined(new Automatic(), new Nearest(), new CandidateFilter(TargetRelations.Hostile, 10f)));
            var enemy = Enemy(new Vector2(4f, 3f));
            var acquired = new List<TargetAcquired>();
            var lost = new List<TargetLost>();
            _game.Root.Events.Subscribe<TargetAcquired>(_game.Root.Lifetime, acquired.Add);
            _game.Root.Events.Subscribe<TargetLost>(_game.Root.Lifetime, lost.Add);

            _game.Advance(0.5f);

            EntityModel held;
            Assert.That(controller.TryGetTarget(out held), Is.True);
            Assert.That(held, Is.EqualTo(ModelOf(enemy)));
            Assert.That(acquired.Count, Is.EqualTo(1));
            Assert.That(controller.Aim.y, Is.EqualTo(0.6f).Within(0.001f), "toward (4, 3)");

            Move(enemy, new Vector2(40f, 0f));
            _game.Advance(0.5f);
            Assert.That(lost.Count, Is.EqualTo(1));
            Assert.That(lost[0].Reason, Is.EqualTo(TargetLostReason.OutOfRange));
        }

        [Test]
        public void The_aim_comes_from_the_aim_source_and_otherwise_from_the_facing() {
            var seeker = Seeker(Vector2.zero);
            var controller = Controlled(seeker, Defined(new AimOnly()));
            seeker.transform.localScale = new Vector3(-1f, 1f, 1f);
            Assert.That(controller.Aim, Is.EqualTo(Vector2.left));

            var source = seeker.AddComponent<TestAim>();
            source.Value = new Vector2(0f, 2f);
            var fresh = seeker.AddComponent<TargetingController>();
            fresh.Definition = controller.Definition;
            Assert.That(fresh.Aim.y, Is.EqualTo(1f).Within(0.0001f));
        }

        [Test]
        public void An_action_is_aimed_by_the_entitys_targeting_controller() {
            var enemy = Enemy(new Vector2(0f, 6f));
            var magnitude = new FixedMagnitude();
            Set(magnitude, "_amount", 30f);
            var entry = new DamageEntry();
            Set(entry, "_target", _health);
            Set(entry, "_damageValue", magnitude);
            var action = Made(ScriptableObject.CreateInstance<CombatActionDefinition>());
            action.name = "Shot";
            Set(action, "_uniqueId", UniqueId.FromKey("test.action.TargetedShot"));
            action.AddTrait(new DealsDamage(entry));
            var hitscan = new HitscanDelivery();
            typeof(HitscanDelivery).GetField("_range", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(hitscan, 20f);
            action.AddTrait(new Delivers(hitscan));

            var seeker = Spawn("Shooter", Vector2.zero, _playerEntity, go => {
                go.AddComponent<DamageController>();
                var controller = go.AddComponent<CombatActionController>();
                var mount = new CombatActionMount();
                Set(mount, "_name", "Shot");
                Set(mount, "_action", action);
                Set(controller, "_mounts", new List<CombatActionMount> { mount });
            });
            var actions = seeker.GetComponent<CombatActionController>();

            Assert.That(actions.Perform(actions.FindMount("Shot")), Is.True);
            Assert.That(enemy.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(100f), "it faces right, so it misses a target above");

            var targeting = Controlled(seeker, Defined(new Automatic(), new Nearest(), new CandidateFilter(TargetRelations.Hostile, 10f)));
            targeting.Refresh();
            Assert.That(actions.Perform(actions.FindMount("Shot")), Is.True);

            Assert.That(enemy.GetComponent<DamageController>().ValueOf(_health), Is.EqualTo(70f), "aimed at it");
        }
    }
}
