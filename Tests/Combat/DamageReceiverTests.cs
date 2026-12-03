using System.Collections.Generic;
using System.Linq;
using BBUnity.Statistics;
using BBUnity.Statistics.Tests;
using BBUnity.Tags;
using BBUnity.TestSupport;
using BBUnity.Identity;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Combat.Tests {

    /// <summary>
    /// The damage pipeline on a built entity with no scene: the default mitigation rule against the numbers the old combat controller
    /// produced, immunity, the damage order, preview, and interceptors.
    /// </summary>
    public class DamageReceiverTests : StatisticTestBase {

        private TestGame _game;
        private TagDefinition _fire;
        private ResourceStatisticDefinition _health;

        [SetUp]
        public void SetUp() {
            _game = TestGame.Create();
            _fire = Tag("Fire");
            _health = Resource("Health", 100f);
        }

        [TearDown]
        public void TearDown() {
            _game.Dispose();
        }

        private ValueStatisticDefinition Resistance(string name, float amount, ResistanceKind kind) {
            var resists = new Resists();
            Set(resists, "_damageType", _fire);
            Set(resists, "_kind", kind);
            return Value(name, amount, resists);
        }

        private DamageReceiver ReceiverOf(BBUnity.Entities.EntityModel model) {
            return new DamageReceiver(model.Id, model.Statistics, model.Tags, Made(MitigationDefinition.CreateDefault()), _game.Root.Events);
        }

        private HitInfo Hit(ResourceStatisticDefinition target, float amount, params TagDefinition[] tags) {
            return new HitInfo(new[] { new StatisticDamage(target, amount) }, tags);
        }

        // ---- the default rule, against what the old controller computed ----

        // raw, percentage resistances, flat resistances, expected after mitigation (old MitigateDamage with a minimum of 1)
        private static readonly object[][] Golden = {
            new object[] { 10f, new float[0], new float[0], 10f },
            new object[] { 10f, new[] { 0.25f, 0.25f }, new float[0], 5f },
            new object[] { 10f, new[] { 0.5f }, new[] { 2f }, 3f },
            new object[] { 10f, new float[0], new[] { 20f }, 1f },
            new object[] { 10f, new[] { 1.5f }, new float[0], 1f },
            new object[] { 10f, new[] { 0.5f }, new[] { 1f, 1f }, 3f },
            new object[] { 0f, new[] { 0.5f }, new[] { 1f }, 0f },
        };

        [Test]
        public void The_default_rule_gives_the_numbers_the_old_controller_gave() {
            foreach (var row in Golden) {
                var raw = (float)row[0];
                var percentages = (float[])row[1];
                var flats = (float[])row[2];

                var definitions = new List<StatisticDefinition> { _health };
                for (var i = 0; i < percentages.Length; i++) definitions.Add(Resistance("P" + i, percentages[i], ResistanceKind.Percentage));
                for (var i = 0; i < flats.Length; i++) definitions.Add(Resistance("F" + i, flats[i], ResistanceKind.Flat));
                var model = Model(_game, definitions.ToArray());
                var receiver = ReceiverOf(model);

                var result = receiver.Receive(Hit(_health, raw, _fire));

                var expected = (float)row[3];
                var entry = result.Entries.Single();
                Assert.That(entry.Mitigated, Is.EqualTo(expected).Within(0.0001f), "mitigated for raw " + raw);
                Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(100f - expected).Within(0.0001f), "health after raw " + raw);
                model.Lifetime.End();
            }
        }

        [Test]
        public void A_resistance_to_another_damage_type_does_nothing() {
            var cold = Tag("Cold");
            var resists = new Resists();
            Set(resists, "_damageType", cold);
            var model = Model(_game, _health, Value("ColdRes", 0.5f, resists));

            var result = ReceiverOf(model).Receive(Hit(_health, 10f, _fire));

            Assert.That(result.Entries.Single().Mitigated, Is.EqualTo(10f));
        }

        [Test]
        public void A_damage_types_own_tag_picks_the_resistance_over_the_hits_tags() {
            var resists = new Resists();
            Set(resists, "_damageType", _fire);
            var model = Model(_game, _health, Value("FireRes", 0.5f, resists));
            var hit = new HitInfo(new[] { new StatisticDamage(_health, 10f, _fire) });

            var result = ReceiverOf(model).Receive(hit);

            Assert.That(result.Entries.Single().Mitigated, Is.EqualTo(5f));
        }

        // ---- immunity ----

        [Test]
        public void A_resource_ignores_damage_only_while_its_immunity_tag_is_present() {
            var immune = Tag("PoiseImmune");
            var poise = Resource("Poise", 100f, new IgnoresDamageWhile(TagQuery.MustHave(immune)));
            var model = Model(_game, _health, poise);
            var receiver = ReceiverOf(model);
            var hit = new HitInfo(new[] { new StatisticDamage(poise, 10f), new StatisticDamage(_health, 10f) });

            model.Tags.Add(immune, model.Id);
            var blocked = receiver.Receive(hit);
            Assert.That(model.Statistics.Get(poise).Current, Is.EqualTo(100f));
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(90f), "only the named resource is immune");
            Assert.That(blocked.Entries[0].Immune, Is.True);

            model.Tags.Remove(immune, model.Id);
            receiver.Receive(hit);
            Assert.That(model.Statistics.Get(poise).Current, Is.EqualTo(90f));
        }

        // ---- damage order ----

        [Test]
        public void A_resource_in_front_takes_the_hit_first_and_the_rest_overflows_to_the_target() {
            var shield = Resource("Shield", 30f, new DamageOrder(0, _health));
            var model = Model(_game, _health, shield);

            var result = ReceiverOf(model).Receive(Hit(_health, 50f));

            Assert.That(model.Statistics.Get(shield).Current, Is.EqualTo(0f));
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(80f));
            var entry = result.Entries.Single();
            Assert.That(entry.Absorbed.Single().Amount, Is.EqualTo(30f));
            Assert.That(entry.Taken, Is.EqualTo(20f));
        }

        [Test]
        public void A_shield_emptied_by_one_entry_has_nothing_left_for_the_next() {
            var shield = Resource("Shield", 30f, new DamageOrder(0, _health));
            var model = Model(_game, _health, shield);
            var hit = new HitInfo(new[] { new StatisticDamage(_health, 20f), new StatisticDamage(_health, 20f) });

            ReceiverOf(model).Receive(hit);

            Assert.That(model.Statistics.Get(shield).Current, Is.EqualTo(0f));
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(90f));
        }

        [Test]
        public void Lower_orders_take_damage_first() {
            var ward = Resource("Ward", 10f, new DamageOrder(1, _health));
            var shield = Resource("Shield", 10f, new DamageOrder(0, _health));
            var model = Model(_game, _health, ward, shield);

            var result = ReceiverOf(model).Receive(Hit(_health, 15f));

            Assert.That(result.Entries.Single().Absorbed.Select(a => a.Statistic), Is.EqualTo(new[] { shield, ward }));
            Assert.That(model.Statistics.Get(shield).Current, Is.EqualTo(0f));
            Assert.That(model.Statistics.Get(ward).Current, Is.EqualTo(5f));
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(100f));
        }

        [Test]
        public void A_partial_absorption_takes_only_its_share() {
            var shield = Resource("Shield", 100f, new DamageOrder(0, _health).WithAbsorption(0.5f));
            var model = Model(_game, _health, shield);

            ReceiverOf(model).Receive(Hit(_health, 20f));

            Assert.That(model.Statistics.Get(shield).Current, Is.EqualTo(90f));
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(90f));
        }

        [Test]
        public void A_resource_that_only_takes_some_hits_lets_the_others_through() {
            var ward = Resource("FireWard", 50f, new DamageOrder(0, _health).OnlyForHits(TagQuery.MustHave(_fire)));
            var model = Model(_game, _health, ward);
            var receiver = ReceiverOf(model);

            receiver.Receive(Hit(_health, 10f));
            Assert.That(model.Statistics.Get(ward).Current, Is.EqualTo(50f));
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(90f));

            receiver.Receive(Hit(_health, 10f, _fire));
            Assert.That(model.Statistics.Get(ward).Current, Is.EqualTo(40f));
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(90f));
        }

        [Test]
        public void Damage_beyond_what_the_target_has_is_overkill() {
            var model = Model(_game, _health);

            var result = ReceiverOf(model).Receive(Hit(_health, 130f));

            Assert.That(result.Entries.Single().Taken, Is.EqualTo(100f));
            Assert.That(result.Entries.Single().Overkill, Is.EqualTo(30f));
        }

        // ---- preview ----

        [Test]
        public void Preview_changes_nothing_and_matches_the_real_hit() {
            var shield = Resource("Shield", 30f, new DamageOrder(0, _health));
            var model = Model(_game, _health, shield, Resistance("FireRes", 0.5f, ResistanceKind.Percentage));
            var receiver = ReceiverOf(model);
            var hits = 0;
            var damaged = 0;
            receiver.Hit += _ => hits++;
            _game.Root.Events.Subscribe<EntityDamaged>(_game.Root.Lifetime, _ => damaged++);
            var hit = Hit(_health, 100f, _fire);

            var preview = receiver.Preview(hit);

            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(100f));
            Assert.That(model.Statistics.Get(shield).Current, Is.EqualTo(30f));
            Assert.That(hits + damaged, Is.EqualTo(0), "a preview raises nothing");

            var real = receiver.Receive(hit);

            Assert.That(real.Entries.Count, Is.EqualTo(preview.Entries.Count));
            Assert.That(real.Entries[0].Mitigated, Is.EqualTo(preview.Entries[0].Mitigated));
            Assert.That(real.Entries[0].Taken, Is.EqualTo(preview.Entries[0].Taken));
            Assert.That(real.Entries[0].Absorbed.Select(a => a.Amount), Is.EqualTo(preview.Entries[0].Absorbed.Select(a => a.Amount)));
            Assert.That(model.Statistics.Get(shield).Current, Is.EqualTo(0f));
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(80f));
        }

        // ---- interceptors ----

        private sealed class FakeInterceptor : IDamageInterceptor {
            public int Priority { get; set; }
            public bool CanPreview { get; set; } = true;
            public bool Takes { get; set; }
            public int Tried;
            public List<string> Log;
            public string Name;

            public bool WouldIntercept(in HitInfo hit) { return Takes; }
            public bool TryIntercept(in HitInfo hit) { Tried++; if (Log != null) Log.Add(Name); return Takes; }
        }

        [Test]
        public void Interceptors_run_by_priority_and_the_first_to_take_the_hit_stops_the_rest() {
            var model = Model(_game, _health);
            var receiver = ReceiverOf(model);
            var log = new List<string>();
            var late = new FakeInterceptor { Priority = 5, Takes = true, Log = log, Name = "late" };
            var declines = new FakeInterceptor { Priority = 1, Takes = false, Log = log, Name = "declines" };
            var takes = new FakeInterceptor { Priority = 3, Takes = true, Log = log, Name = "takes" };
            receiver.AddInterceptor(late);
            receiver.AddInterceptor(declines);
            receiver.AddInterceptor(takes);
            var hits = 0;
            var intercepted = 0;
            var blocked = 0;
            receiver.Hit += _ => hits++;
            receiver.HitIntercepted += _ => intercepted++;
            _game.Root.Events.Subscribe<HitBlocked>(_game.Root.Lifetime, _ => blocked++);

            var result = receiver.Receive(Hit(_health, 10f));

            Assert.That(log, Is.EqualTo(new[] { "declines", "takes" }));
            Assert.That(late.Tried, Is.EqualTo(0));
            Assert.That(result.Intercepted, Is.True);
            Assert.That(model.Statistics.Get(_health).Current, Is.EqualTo(100f));
            Assert.That(hits, Is.EqualTo(0));
            Assert.That(intercepted, Is.EqualTo(1));
            Assert.That(blocked, Is.EqualTo(1));
        }

        [Test]
        public void An_owners_interceptors_are_removed_together() {
            var model = Model(_game, _health);
            var receiver = ReceiverOf(model);
            var owner = UniqueId.FromKey("test.owner");
            receiver.AddInterceptor(new FakeInterceptor { Takes = true }, owner);
            receiver.AddInterceptor(new FakeInterceptor { Takes = true }, owner);
            var other = new FakeInterceptor { Takes = false };
            receiver.AddInterceptor(other);

            Assert.That(receiver.RemoveInterceptors(owner), Is.EqualTo(2));

            Assert.That(receiver.InterceptorCount, Is.EqualTo(1));
            Assert.That(receiver.Receive(Hit(_health, 10f)).Intercepted, Is.False);
        }

        [Test]
        public void Preview_reports_a_previewable_interceptor_taking_the_hit_without_trying_it() {
            var model = Model(_game, _health);
            var receiver = ReceiverOf(model);
            var takes = new FakeInterceptor { Takes = true };
            receiver.AddInterceptor(takes);

            var preview = receiver.Preview(Hit(_health, 10f));

            Assert.That(preview.Intercepted, Is.True);
            Assert.That(preview.Entries, Is.Empty);
            Assert.That(takes.Tried, Is.EqualTo(0), "a preview has no side effects");
        }

        [Test]
        public void Preview_with_a_timed_interceptor_keeps_the_numbers_and_says_it_may_be_intercepted() {
            var model = Model(_game, _health);
            var receiver = ReceiverOf(model);
            var parry = new FakeInterceptor { CanPreview = false, Takes = true };
            receiver.AddInterceptor(parry);

            var preview = receiver.Preview(Hit(_health, 10f));

            Assert.That(preview.MayBeIntercepted, Is.True);
            Assert.That(preview.Intercepted, Is.False);
            Assert.That(preview.Entries.Single().Taken, Is.EqualTo(10f));
            Assert.That(parry.Tried, Is.EqualTo(0));
        }

        // ---- events ----

        [Test]
        public void A_hit_publishes_what_was_taken_across_every_resource() {
            var shield = Resource("Shield", 30f, new DamageOrder(0, _health));
            var model = Model(_game, _health, shield);
            var events = new List<EntityDamaged>();
            _game.Root.Events.Subscribe<EntityDamaged>(_game.Root.Lifetime, events.Add);
            var attacker = new BBUnity.Entities.EntityRef(UniqueId.FromKey("test.attacker"));
            var hit = new HitInfo(new[] { new StatisticDamage(_health, 50f) }, null, null, attacker);

            ReceiverOf(model).Receive(hit);
            _game.Tick();

            Assert.That(events.Count, Is.EqualTo(1));
            Assert.That(events[0].Total, Is.EqualTo(50f));
            Assert.That(events[0].Entity, Is.EqualTo(model.Id));
            Assert.That(events[0].Attacker, Is.EqualTo(attacker.Id));
        }

        [Test]
        public void A_hit_that_deals_nothing_publishes_nothing() {
            var model = Model(_game, _health);
            var damaged = 0;
            _game.Root.Events.Subscribe<EntityDamaged>(_game.Root.Lifetime, _ => damaged++);

            ReceiverOf(model).Receive(Hit(_health, 0f));
            _game.Tick();

            Assert.That(damaged, Is.EqualTo(0));
        }
    }
}
