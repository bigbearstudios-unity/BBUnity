using System.Collections.Generic;
using BBUnity.Combat.Delivery;
using BBUnity.Combat.Log;
using BBUnity.Conditions;
using BBUnity.Entities;
using BBUnity.Entities.Building;
using BBUnity.Events;
using BBUnity.Identity;
using BBUnity.Statistics;
using BBUnity.Statistics.Tests;
using BBUnity.Tags;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Combat.Tests {

    /// <summary>
    /// The in-combat rule, the combat log (entries, ring buffer, counters in their scopes, the combo, game-defined stats) and the hit trace, on data-only
    /// entities: hits go through <see cref="HitLanding"/>, so the team rules, the events and the pipeline are the real ones.
    /// </summary>
    public class CombatLogTests : StatisticTestBase {

        private TestGame _game;
        private ResourceStatisticDefinition _health;
        private TeamDefinition _player;
        private TeamDefinition _undead;
        private TagDefinition _inCombat;
        private CombatActionDefinition _action;

        [SetUp]
        public void SetUp() {
            _game = TestGame.Create();
            _health = Resource("Health", 100f);
            _player = Team("Player");
            _undead = Team("Undead");
            _inCombat = Made(ScriptableObject.CreateInstance<TagDefinition>());
            _inCombat.name = "InCombat";
            Set(_inCombat, "_uniqueId", UniqueId.FromKey("test.tag.InCombat"));
            Set(_inCombat, "_publishOnBus", true);
            _action = Made(ScriptableObject.CreateInstance<CombatActionDefinition>());
            _action.name = "Swing";
            Set(_action, "_uniqueId", UniqueId.FromKey("test.action.LogSwing"));
            _game.Session.Register(new CombatRelations());
            _game.Session.CombatPresence.Configure(_inCombat, 5f);
        }

        [TearDown]
        public void TearDown() {
            _game.Dispose();
        }

        private TeamDefinition Team(string name) {
            var team = Made(ScriptableObject.CreateInstance<TeamDefinition>());
            team.name = name;
            Set(team, "_uniqueId", UniqueId.FromKey("test.team." + name));
            return team;
        }

        private EntityModel On(TeamDefinition team) {
            var traits = team != null ? new Composition.Trait[] { new Team(team) } : new Composition.Trait[0];
            return Build(_game, Entity(new[] { new StatisticEntry(_health) }, traits));
        }

        private static HitInfo Hit(EntityModel attacker, ResourceStatisticDefinition statistic, float amount, bool indirect = false, CombatActionDefinition action = null, bool critical = false) {
            return new HitInfo(new[] { new StatisticDamage(statistic, amount) }, attacker: attacker != null ? new EntityRef(attacker) : default, action: action, isCritical: critical, isIndirect: indirect);
        }

        private bool Land(EntityModel attacker, EntityModel target, float amount = 10f, bool indirect = false, bool critical = false) {
            return HitLanding.TryLandOn(attacker, target, Hit(attacker, _health, amount, indirect, _action, critical));
        }

        private CombatLog Log => _game.Session.CombatLog;

        private CombatPresence Presence => _game.Session.CombatPresence;

        // ---- in combat ----

        [Test]
        public void A_hostile_hit_puts_both_sides_in_combat_and_says_so_on_the_bus() {
            var player = On(_player);
            var skeleton = On(_undead);
            var started = new List<CombatStarted>();
            _game.Root.Events.Subscribe<CombatStarted>(_game.Root.Lifetime, started.Add);

            Land(player, skeleton);

            Assert.That(Presence.IsInCombat(player), Is.True);
            Assert.That(Presence.IsInCombat(skeleton), Is.True);
            Assert.That(started.ConvertAll(s => s.Entity), Is.EquivalentTo(new[] { player.Id, skeleton.Id }));
        }

        [Test]
        public void The_tag_goes_after_the_delay_and_every_hit_restarts_it() {
            var player = On(_player);
            var skeleton = On(_undead);
            var ended = new List<CombatEnded>();
            _game.Root.Events.Subscribe<CombatEnded>(_game.Root.Lifetime, ended.Add);

            Land(player, skeleton);
            _game.Advance(4f);
            Assert.That(Presence.IsInCombat(player), Is.True, "4 seconds into 5");

            Land(skeleton, player);
            _game.Advance(4f);
            Assert.That(Presence.IsInCombat(player), Is.True, "the second hit started the five seconds again");

            _game.Advance(2f);
            Assert.That(Presence.IsInCombat(player), Is.False);
            Assert.That(Presence.IsInCombat(skeleton), Is.False);
            Assert.That(ended.Count, Is.EqualTo(2));
        }

        [Test]
        public void Friends_neutral_things_refused_hits_and_damage_over_time_do_not_count() {
            var player = On(_player);
            var friend = On(_player);
            var crate = On(null);
            var skeleton = On(_undead);

            Land(player, friend);
            Land(player, crate);
            Land(player, player);
            Land(player, skeleton, 5f, indirect: true);

            Assert.That(Presence.IsInCombat(player), Is.False);
            Assert.That(Presence.IsInCombat(crate), Is.False);
            Assert.That(Presence.PairCount, Is.EqualTo(0));
        }

        [Test]
        public void Two_opponents_must_both_let_go_and_a_death_releases_its_count_at_once() {
            var player = On(_player);
            var first = On(_undead);
            var second = On(_undead);

            Land(player, first);
            _game.Advance(3f);
            Land(player, second);
            _game.Advance(3f);
            Assert.That(Presence.IsInCombat(player), Is.True, "the first has lapsed but the second has not");
            Assert.That(Presence.IsInCombat(first), Is.False);

            _game.Root.Events.Publish(new EntityDied(second.Id, player.Id));
            Assert.That(Presence.IsInCombat(player), Is.False, "the opponent died");
        }

        [Test]
        public void Another_source_keeps_the_tag_for_as_long_as_it_likes() {
            var player = On(_player);
            var skeleton = On(_undead);
            var arena = UniqueId.FromKey("test.arena");
            player.Tags.Add(_inCombat, arena);

            Land(player, skeleton);
            _game.Advance(10f);
            Assert.That(Presence.IsInCombat(player), Is.True, "the arena still holds it");
            Assert.That(Presence.IsInCombat(skeleton), Is.False);

            player.Tags.Remove(_inCombat, arena);
            Assert.That(Presence.IsInCombat(player), Is.False);
        }

        [Test]
        public void With_no_tag_the_rule_does_nothing() {
            Presence.Configure(null, 5f);
            var player = On(_player);
            var skeleton = On(_undead);

            Land(player, skeleton);

            Assert.That(Presence.IsInCombat(player), Is.False);
            Assert.That(Presence.PairCount, Is.EqualTo(0));
        }

        // ---- the log ----

        [Test]
        public void A_hit_writes_what_it_did_before_and_after_mitigation() {
            var player = On(_player);
            var skeleton = On(_undead);
            var entries = new List<CombatLogEntry>();
            Log.Written += entries.Add;

            Land(player, skeleton, 30f, critical: true);

            Assert.That(entries.Count, Is.EqualTo(1));
            var entry = entries[0];
            Assert.That(entry.Kind, Is.EqualTo(CombatLogKind.Hit));
            Assert.That(entry.Source, Is.EqualTo(player.Id));
            Assert.That(entry.Target, Is.EqualTo(skeleton.Id));
            Assert.That(entry.Action, Is.EqualTo(_action.Id));
            Assert.That(entry.Raw, Is.EqualTo(30f));
            Assert.That(entry.Dealt, Is.EqualTo(30f));
            Assert.That(entry.Has(CombatLogFlags.Critical), Is.True);
            Assert.That(Log.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_hit_past_what_is_left_records_the_overkill() {
            var player = On(_player);
            var skeleton = On(_undead);
            skeleton.Statistics.Get(_health).Damage(90f);

            Land(player, skeleton, 30f);

            var entry = Log[Log.Count - 1];
            Assert.That(entry.Dealt, Is.EqualTo(10f));
            Assert.That(entry.Overkill, Is.EqualTo(20f));
            Assert.That(entry.Has(CombatLogFlags.Overkill), Is.True);
        }

        [Test]
        public void A_refused_hit_is_logged_with_the_reason() {
            var player = On(_player);
            var friend = On(_player);

            Assert.That(Land(player, friend), Is.False);

            var entry = Log[Log.Count - 1];
            Assert.That(entry.Kind, Is.EqualTo(CombatLogKind.Refused));
            Assert.That(entry.Refusal, Is.EqualTo(HitRefusal.FriendlyFireOff));
            Assert.That(entry.Has(CombatLogFlags.FriendlyFire), Is.True);
        }

        [Test]
        public void The_ring_buffer_keeps_the_newest_and_drops_the_oldest() {
            var small = new CombatLog(_game.Session, _game.Root.Events, 16, 0);
            var player = On(_player);
            var skeleton = On(_undead);

            for (var i = 1; i <= 20; i++) Land(player, skeleton, i);

            Assert.That(small.Count, Is.EqualTo(16));
            Assert.That(small[0].Raw, Is.EqualTo(5f), "hits 1 to 4 were overwritten");
            Assert.That(small[15].Raw, Is.EqualTo(20f));
            var last = new List<CombatLogEntry>();
            small.CopyTo(last, 3);
            Assert.That(last.ConvertAll(e => e.Raw), Is.EqualTo(new[] { 18f, 19f, 20f }));
        }

        [Test]
        public void Healing_a_death_and_a_status_effect_are_logged() {
            var player = On(_player);
            var skeleton = On(_undead);
            player.Statistics.Get(_health).Damage(50f);

            player.Statistics.Get(_health).Restore(20f, skeleton.Id);
            _game.Root.Events.Publish(new EntityDied(skeleton.Id, player.Id));

            Assert.That(Log[Log.Count - 2].Kind, Is.EqualTo(CombatLogKind.Healed));
            Assert.That(Log[Log.Count - 2].Dealt, Is.EqualTo(20f));
            Assert.That(Log[Log.Count - 1].Kind, Is.EqualTo(CombatLogKind.Died));
            Assert.That(Log[Log.Count - 1].Source, Is.EqualTo(player.Id), "the killer");
        }

        // ---- counters ----

        [Test]
        public void A_tracked_entitys_counters_follow_what_it_dealt_took_healed_and_killed() {
            var player = On(_player);
            var skeleton = On(_undead);
            Log.Track(player.Id);

            Land(player, skeleton, 30f);
            Land(player, skeleton, 20f);
            Land(skeleton, player, 15f);
            player.Statistics.Get(_health).Restore(5f);
            _game.Root.Events.Publish(new EntityDied(skeleton.Id, player.Id));

            var run = Log.Of(player.Id, CombatScope.Run);
            Assert.That(run.Get(CombatStat.DamageDealt), Is.EqualTo(50f));
            Assert.That(run.Get(CombatStat.DamageTaken), Is.EqualTo(15f));
            Assert.That(run.Get(CombatStat.HighestHit), Is.EqualTo(30f));
            Assert.That(run.Get(CombatStat.HitsLanded), Is.EqualTo(2f));
            Assert.That(run.Get(CombatStat.Healing), Is.EqualTo(5f));
            Assert.That(run.Get(CombatStat.Kills), Is.EqualTo(1f));
            Assert.That(Log.Of(skeleton.Id, CombatScope.Run), Is.Null, "an untracked entity is not counted");
        }

        [Test]
        public void An_encounter_starts_again_when_combat_begins_and_a_run_when_asked_while_the_session_keeps_everything() {
            var player = On(_player);
            var first = On(_undead);
            var second = On(_undead);
            Log.Track(player.Id);

            Land(player, first, 30f);
            Assert.That(Log.Of(player.Id, CombatScope.Encounter).Get(CombatStat.DamageDealt), Is.EqualTo(30f));

            _game.Advance(10f);
            Land(player, second, 10f);
            Assert.That(Log.Of(player.Id, CombatScope.Encounter).Get(CombatStat.DamageDealt), Is.EqualTo(10f), "a new fight");
            Assert.That(Log.Of(player.Id, CombatScope.Run).Get(CombatStat.DamageDealt), Is.EqualTo(40f));

            Log.ResetRun();
            Assert.That(Log.Of(player.Id, CombatScope.Run).Get(CombatStat.DamageDealt), Is.EqualTo(0f));
            Assert.That(Log.Of(player.Id, CombatScope.Session).Get(CombatStat.DamageDealt), Is.EqualTo(40f));
        }

        [Test]
        public void The_combo_counts_hits_inside_the_window_and_breaks_on_a_pause_or_a_hit_taken() {
            var player = On(_player);
            var skeleton = On(_undead);
            Log.Track(player.Id);

            Land(player, skeleton, 1f);
            _game.Advance(1f);
            Land(player, skeleton, 1f);
            _game.Advance(1f);
            Land(player, skeleton, 1f);
            Assert.That(Log.ComboOf(player.Id), Is.EqualTo(3));

            _game.Advance(3f);
            Assert.That(Log.ComboOf(player.Id), Is.EqualTo(0), "the window passed");
            Land(player, skeleton, 1f);
            Assert.That(Log.ComboOf(player.Id), Is.EqualTo(1));
            Land(player, skeleton, 1f);
            Land(skeleton, player, 1f);
            Assert.That(Log.ComboOf(player.Id), Is.EqualTo(0), "taking a hit breaks it");
            Assert.That(Log.Of(player.Id, CombatScope.Run).Get(CombatStat.LongestCombo), Is.EqualTo(3f));
        }

        [Test]
        public void A_game_defined_stat_counts_the_events_its_condition_allows() {
            var player = On(_player);
            var skeleton = On(_undead);
            var human = On(_player);
            var boss = Made(ScriptableObject.CreateInstance<TagDefinition>());
            boss.name = "Boss";
            Set(boss, "_uniqueId", UniqueId.FromKey("test.tag.Boss"));
            skeleton.Tags.Add(boss, UniqueId.FromKey("test.src"));
            Log.Track(player.Id);

            var bossDamage = Made(ScriptableObject.CreateInstance<CombatStatDefinition>());
            Set(bossDamage, "_uniqueId", UniqueId.FromKey("test.stat.bossDamage"));
            Set(bossDamage, "_event", CombatStatEvent.HitLanded);
            Set(bossDamage, "_value", CombatStatValue.Dealt);
            Set(bossDamage, "_condition", new HasTags(TagQuery.MustHave(boss), HasTags.Subject.Target));
            var biggest = Made(ScriptableObject.CreateInstance<CombatStatDefinition>());
            Set(biggest, "_uniqueId", UniqueId.FromKey("test.stat.biggest"));
            Set(biggest, "_value", CombatStatValue.Dealt);
            Set(biggest, "_aggregation", CombatStatAggregation.Max);
            Log.Add(bossDamage);
            Log.Add(biggest);

            Land(player, skeleton, 25f);
            Land(player, skeleton, 10f);
            HitLanding.TryLandOn(player, human, Hit(player, _health, 99f, action: _action), null);

            Assert.That(Log.Of(player.Id, CombatScope.Run).Get(bossDamage), Is.EqualTo(35f), "only hits on a Boss");
            Assert.That(Log.Of(player.Id, CombatScope.Run).Get(biggest), Is.EqualTo(25f), "the largest that landed (the friend's was refused)");
        }

        // ---- the hit trace ----

        [Test]
        public void A_trace_explains_a_hit_step_by_step_and_a_refusal_by_its_reason() {
            var player = On(_player);
            var skeleton = On(_undead);
            var friend = On(_player);

            Land(player, skeleton, 12f);
            Land(player, friend);

            var traces = new List<HitTrace>();
            Log.TracesFor(skeleton.Id, traces);
            Assert.That(traces.Count, Is.EqualTo(1));
            var text = traces[0].Describe();
            Assert.That(text, Does.Contain("Swing"));
            Assert.That(text, Does.Contain("Health"));
            Assert.That(text, Does.Contain("raw 12"));
            Assert.That(text, Does.Contain("PercentageResistanceStep"));
            Assert.That(text, Does.Contain("took 12"));

            traces.Clear();
            Log.TracesFor(friend.Id, traces);
            Assert.That(traces[0].Outcome, Is.EqualTo(HitTraceOutcome.Refused));
            Assert.That(traces[0].Describe(), Does.Contain("FriendlyFireOff"));
        }

        [Test]
        public void A_trace_records_each_mitigation_step_with_its_before_and_after() {
            var player = On(_player);
            var skeleton = On(_undead);

            Land(player, skeleton, 40f);
            var traces = new List<HitTrace>();
            Log.TracesFor(skeleton.Id, traces);

            var entry = traces[0].Result.Entries[0];
            Assert.That(entry.Steps, Is.Not.Null);
            Assert.That(entry.Steps.Count, Is.EqualTo(3), "percentage, flat, minimum");
            Assert.That(entry.Steps[0].Before, Is.EqualTo(40f));
            Assert.That(entry.Steps[2].After, Is.EqualTo(40f));
        }
    }
}
