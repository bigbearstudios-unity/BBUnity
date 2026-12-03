using System.Collections.Generic;
using System.Reflection;
using BBUnity.Entities;
using BBUnity.Entities.Building;
using BBUnity.Events;
using BBUnity.Identity;
using BBUnity.Magnitudes;
using BBUnity.Support.Validation;
using BBUnity.Tags;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Statistics.Tests {

    public class StatisticModelTests {

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown() {
            foreach (var made in _made) { if (made != null) Object.DestroyImmediate(made); }
            _made.Clear();
        }

        private static void Set(object target, string field, object value) {
            // The field may be private on a base class (a definition's id), which GetField on the derived type does not find.
            for (var type = target.GetType(); type != null; type = type.BaseType) {
                var info = type.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (info != null) { info.SetValue(target, value); return; }
            }
            throw new System.ArgumentException("No field " + field + " on " + target.GetType().Name);
        }

        private static UniqueId Source(string key) { return UniqueId.FromKey("test.source." + key); }

        private ValueStatisticDefinition Value(string name, float baseValue = 10f, NumberKind kind = NumberKind.Float, params StatisticTrait[] traits) {
            var definition = ScriptableObject.CreateInstance<ValueStatisticDefinition>();
            definition.name = name;
            Set(definition, "_uniqueId", UniqueId.FromKey("test.stat." + name));
            Set(definition, "_baseValue", baseValue);
            Set(definition, "_numberKind", kind);
            foreach (var trait in traits) definition.AddTrait(trait);
            _made.Add(definition);
            return definition;
        }

        private ResourceStatisticDefinition Resource(string name, float max = 100f, float min = 0f, ResetBehavior reset = ResetBehavior.ToMaximum,
            MaximumChangeBehavior onMaximum = MaximumChangeBehavior.ClampOnly, NumberKind kind = NumberKind.Float) {
            var definition = ScriptableObject.CreateInstance<ResourceStatisticDefinition>();
            definition.name = name;
            Set(definition, "_uniqueId", UniqueId.FromKey("test.stat." + name));
            Set(definition, "_baseMaximum", max);
            Set(definition, "_minimum", min);
            Set(definition, "_reset", reset);
            Set(definition, "_onMaximumChange", onMaximum);
            Set(definition, "_numberKind", kind);
            _made.Add(definition);
            return definition;
        }

        private TagDefinition Tag(string name, TagDefinition parent = null) {
            var tag = ScriptableObject.CreateInstance<TagDefinition>();
            tag.name = name;
            Set(tag, "_parent", parent);
            _made.Add(tag);
            return tag;
        }

        private static StatisticModifier Mod(ModifierOperation operation, float value, string source = "a", float duration = 0f, StackingRule stacking = StackingRule.Stack) {
            return new StatisticModifier(operation, value, Source(source), duration, stacking);
        }

        // ---- the order of a value ----

        [Test]
        public void A_value_is_the_base_with_flat_added_then_percent_applied_then_overridden() {
            var statistic = new ValueStatistic(Value("Strength", 10f), 10f);

            statistic.AddModifier(Mod(ModifierOperation.Flat, 5f));
            Assert.That(statistic.Value, Is.EqualTo(15f));

            statistic.AddModifier(Mod(ModifierOperation.Percent, 50f, "b"));
            Assert.That(statistic.Value, Is.EqualTo(22.5f), "percent applies to base plus flat");

            statistic.AddModifier(Mod(ModifierOperation.Override, 3f, "c"));
            Assert.That(statistic.Value, Is.EqualTo(3f), "an override replaces the result");
        }

        [Test]
        public void Percent_modifiers_are_summed_not_compounded() {
            var statistic = new ValueStatistic(Value("Speed", 100f), 100f);

            statistic.AddModifier(Mod(ModifierOperation.Percent, 50f, "a"));
            statistic.AddModifier(Mod(ModifierOperation.Percent, -30f, "b"));

            Assert.That(statistic.Value, Is.EqualTo(120f), "+50% and -30% make +20%, not 1.5 x 0.7");
        }

        [Test]
        public void The_last_override_added_wins() {
            var statistic = new ValueStatistic(Value("X"), 10f);

            statistic.AddModifier(Mod(ModifierOperation.Override, 1f, "a"));
            statistic.AddModifier(Mod(ModifierOperation.Override, 2f, "b"));

            Assert.That(statistic.Value, Is.EqualTo(2f));
        }

        [Test]
        public void The_final_value_is_clamped_to_its_range_and_rounded_once() {
            var whole = new ValueStatistic(Value("Level", 10f, NumberKind.Int, new Clamped(1f, 20f)), 10f);

            whole.AddModifier(Mod(ModifierOperation.Percent, 25f));
            Assert.That(whole.Value, Is.EqualTo(13f), "12.5 rounds away from zero");

            whole.AddModifier(Mod(ModifierOperation.Flat, 100f, "b"));
            Assert.That(whole.Value, Is.EqualTo(20f), "clamped to the maximum");
        }

        [Test]
        public void A_rounding_trait_overrides_the_default() {
            var definition = Value("Damage", 10f, NumberKind.Int, new Rounded(RoundingMode.Floor));
            var statistic = new ValueStatistic(definition, 10f);

            statistic.AddModifier(Mod(ModifierOperation.Percent, 29f));

            Assert.That(statistic.Value, Is.EqualTo(12f), "12.9 floors to 12");
        }

        [Test]
        public void A_fraction_statistic_keeps_its_fraction_unless_a_rounding_trait_says_otherwise() {
            var plain = new ValueStatistic(Value("Plain", 1.234f, NumberKind.Float), 1.234f);
            var twoPlaces = new ValueStatistic(Value("Two", 1.2345f, NumberKind.Float, new Rounded(RoundingMode.Nearest, 2)), 1.2345f);

            Assert.That(plain.Value, Is.EqualTo(1.234f));
            Assert.That(twoPlaces.Value, Is.EqualTo(1.23f).Within(0.0001f));
        }

        [Test]
        public void The_value_raises_changed_only_when_it_actually_changes() {
            var statistic = new ValueStatistic(Value("X"), 10f);
            var changes = new List<(float Old, float New)>();
            statistic.Changed += (s, previous, current) => changes.Add((previous, current));

            statistic.AddModifier(Mod(ModifierOperation.Flat, 0f));
            statistic.AddModifier(Mod(ModifierOperation.Flat, 5f, "b"));

            Assert.That(changes, Is.EqualTo(new[] { (10f, 15f) }));
        }

        // ---- sources, stacking, duration ----

        [Test]
        public void Removing_a_source_takes_back_everything_it_applied() {
            var statistic = new ValueStatistic(Value("X"), 10f);
            statistic.AddModifier(Mod(ModifierOperation.Flat, 5f, "item"));
            statistic.AddModifier(Mod(ModifierOperation.Percent, 100f, "item"));
            statistic.AddModifier(Mod(ModifierOperation.Flat, 1f, "other"));

            Assert.That(statistic.RemoveModifiers(Source("item")), Is.EqualTo(2));

            Assert.That(statistic.Value, Is.EqualTo(11f));
        }

        [Test]
        public void Stack_applies_both_replace_keeps_one() {
            var stacking = new ValueStatistic(Value("A"), 0f);
            stacking.AddModifier(Mod(ModifierOperation.Flat, 5f, "s", stacking: StackingRule.Stack));
            stacking.AddModifier(Mod(ModifierOperation.Flat, 5f, "s", stacking: StackingRule.Stack));
            Assert.That(stacking.Value, Is.EqualTo(10f));

            var replacing = new ValueStatistic(Value("B"), 0f);
            replacing.AddModifier(Mod(ModifierOperation.Flat, 5f, "s", stacking: StackingRule.ReplaceSameSource));
            replacing.AddModifier(Mod(ModifierOperation.Flat, 7f, "s", stacking: StackingRule.ReplaceSameSource));
            Assert.That(replacing.Value, Is.EqualTo(7f));
        }

        [Test]
        public void Highest_wins_keeps_the_larger_modifier_from_one_source() {
            var statistic = new ValueStatistic(Value("A"), 0f);

            Assert.That(statistic.AddModifier(Mod(ModifierOperation.Flat, 5f, "s", stacking: StackingRule.HighestWins)), Is.True);
            Assert.That(statistic.AddModifier(Mod(ModifierOperation.Flat, 3f, "s", stacking: StackingRule.HighestWins)), Is.False);
            Assert.That(statistic.Value, Is.EqualTo(5f));
            Assert.That(statistic.AddModifier(Mod(ModifierOperation.Flat, 9f, "s", stacking: StackingRule.HighestWins)), Is.True);
            Assert.That(statistic.Value, Is.EqualTo(9f));
        }

        [Test]
        public void Refresh_restarts_the_duration_of_the_existing_modifier() {
            var statistic = new ValueStatistic(Value("A"), 0f);
            statistic.AddModifier(Mod(ModifierOperation.Flat, 5f, "s", 10f, StackingRule.RefreshDuration));
            statistic.Tick(8f);

            Assert.That(statistic.AddModifier(Mod(ModifierOperation.Flat, 5f, "s", 10f, StackingRule.RefreshDuration)), Is.False);
            statistic.Tick(8f);

            Assert.That(statistic.Value, Is.EqualTo(5f), "it would have expired at 10 without the refresh");
            Assert.That(statistic.ModifierCount, Is.EqualTo(1));
        }

        [Test]
        public void A_timed_modifier_expires_and_a_permanent_one_does_not() {
            var statistic = new ValueStatistic(Value("A"), 0f);
            statistic.AddModifier(Mod(ModifierOperation.Flat, 5f, "timed", 2f));
            statistic.AddModifier(Mod(ModifierOperation.Flat, 1f, "forever"));

            statistic.Tick(1f);
            Assert.That(statistic.Value, Is.EqualTo(6f));
            statistic.Tick(1.5f);
            Assert.That(statistic.Value, Is.EqualTo(1f));
        }

        // ---- resources ----

        [Test]
        public void A_resource_starts_at_its_reset_value() {
            Assert.That(new ResourceStatistic(Resource("Health", 100f)).Current, Is.EqualTo(100f));
            Assert.That(new ResourceStatistic(Resource("Heat", 100f, reset: ResetBehavior.ToMinimum)).Current, Is.EqualTo(0f));
            Assert.That(new ResourceStatistic(Resource("Hunger", 100f, 10f, ResetBehavior.ToZero)).Current, Is.EqualTo(10f), "zero is outside the range, so the minimum");
        }

        [Test]
        public void A_resource_stays_inside_its_range_and_reports_what_changed() {
            var health = new ResourceStatistic(Resource("Health", 100f));
            var changes = new List<StatisticChange>();
            health.Changed += (s, change) => changes.Add(change);

            Assert.That(health.Damage(30f, Source("goblin")), Is.EqualTo(-30f));
            Assert.That(health.Damage(500f), Is.EqualTo(-70f), "only what was left");
            Assert.That(health.IsAtMinimum, Is.True);
            Assert.That(health.Restore(500f), Is.EqualTo(100f));
            Assert.That(health.Damage(0f), Is.EqualTo(0f));

            Assert.That(changes.Count, Is.EqualTo(3), "a change of nothing raises nothing");
            Assert.That(changes[0].Kind, Is.EqualTo(StatisticChangeKind.Damage));
            Assert.That(changes[0].Source, Is.EqualTo(Source("goblin")));
            Assert.That(changes[0].Previous, Is.EqualTo(100f));
            Assert.That(changes[0].Current, Is.EqualTo(70f));
            Assert.That(changes[0].Delta, Is.EqualTo(-30f));
        }

        [Test]
        public void A_change_can_carry_its_cause() {
            var health = new ResourceStatistic(Resource("Health"));
            StatisticChange seen = default;
            health.Changed += (s, change) => seen = change;
            var cause = new object();

            health.Damage(5f, Source("a"), cause);

            Assert.That(seen.Cause, Is.SameAs(cause));
        }

        [Test]
        public void A_whole_number_resource_rounds_what_it_holds() {
            var health = new ResourceStatistic(Resource("Health", 100f, kind: NumberKind.Int));

            health.Change(-0.4f, StatisticChangeKind.Effect);
            Assert.That(health.Current, Is.EqualTo(100f));
            health.Change(-10.5f, StatisticChangeKind.Effect);
            Assert.That(health.Current, Is.EqualTo(90f), "100 - 10.5 = 89.5 rounds half away from zero to 90");
        }

        [Test]
        public void The_maximum_is_a_value_statistic_modifiers_can_change() {
            var health = new ResourceStatistic(Resource("Health", 100f));

            health.Maximum.AddModifier(Mod(ModifierOperation.Percent, 50f));
            Assert.That(health.Maximum.Value, Is.EqualTo(150f));
            Assert.That(health.Current, Is.EqualTo(100f), "raising the maximum leaves the current value (the default)");

            health.Maximum.RemoveModifiers(Source("a"));
            Assert.That(health.Maximum.Value, Is.EqualTo(100f));
        }

        [Test]
        public void Lowering_the_maximum_pulls_the_current_value_down() {
            var health = new ResourceStatistic(Resource("Health", 100f));

            health.Maximum.AddModifier(Mod(ModifierOperation.Flat, -40f));

            Assert.That(health.Current, Is.EqualTo(60f));
        }

        [Test]
        public void Keep_fraction_keeps_the_fraction_and_fill_with_gain_adds_the_gain() {
            var fraction = new ResourceStatistic(Resource("A", 100f, onMaximum: MaximumChangeBehavior.KeepFraction));
            fraction.Damage(50f);
            fraction.Maximum.AddModifier(Mod(ModifierOperation.Flat, 100f));
            Assert.That(fraction.Current, Is.EqualTo(100f), "half of 200");

            var gain = new ResourceStatistic(Resource("B", 100f, onMaximum: MaximumChangeBehavior.FillWithGain));
            gain.Damage(50f);
            gain.Maximum.AddModifier(Mod(ModifierOperation.Flat, 20f));
            Assert.That(gain.Current, Is.EqualTo(70f));
        }

        [Test]
        public void Reset_puts_the_current_value_back() {
            var health = new ResourceStatistic(Resource("Health", 100f));
            health.Damage(60f);

            health.Reset();

            Assert.That(health.Current, Is.EqualTo(100f));
        }

        // ---- the state ----

        private StatisticState State(EventBus bus = null) {
            return new StatisticState(UniqueId.FromKey("test.entity"), bus);
        }

        [Test]
        public void Get_returns_the_right_type_and_fails_clearly_when_the_entity_has_none() {
            var strength = Value("Strength");
            var health = Resource("Health");
            var state = State();
            state.Add(strength);
            state.Add(health);

            ValueStatistic value = state.Get(strength);
            ResourceStatistic resource = state.Get(health);

            Assert.That(value.Value, Is.EqualTo(10f));
            Assert.That(resource.Current, Is.EqualTo(100f));
            Assert.That(() => state.Get(Value("Missing")), Throws.InvalidOperationException.With.Message.Contains("Missing"));
            ValueStatistic none;
            Assert.That(state.TryGet(Value("Other"), out none), Is.False);
            Assert.That(state.TryGet(strength, out none), Is.True);
        }

        [Test]
        public void Adding_a_definition_twice_gives_the_same_statistic() {
            var strength = Value("Strength");
            var state = State();

            Assert.That(state.Add(strength), Is.SameAs(state.Add(strength, 99f)));
            Assert.That(state.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_designer_formula_can_look_a_statistic_up_by_name() {
            var state = State();
            state.Add(Value("Strength", 7f));
            state.Add(Resource("Health", 50f));
            float number;

            Assert.That(state.TryGetNumber("Strength", out number), Is.True);
            Assert.That(number, Is.EqualTo(7f));
            Assert.That(state.TryGetNumber("Health", out number), Is.True);
            Assert.That(number, Is.EqualTo(50f));
            Assert.That(state.TryGetNumber("Nothing", out number), Is.False);
        }

        [Test]
        public void A_modifier_can_target_every_statistic_with_a_tag_including_ones_added_later() {
            var resistance = Tag("Resistance");
            var fire = Value("FireResist", 50f);
            var ice = Value("IceResist", 50f);
            var strength = Value("Strength", 10f);
            Set(fire, "_tags", TagSet.Of(resistance));
            Set(ice, "_tags", TagSet.Of(resistance));
            var state = State();
            state.Add(fire);
            state.Add(strength);

            state.AddModifier(StatisticTarget.WithTag(resistance), Mod(ModifierOperation.Flat, -20f, "curse"));
            state.Add(ice);

            Assert.That(state.Get(fire).Value, Is.EqualTo(30f));
            Assert.That(state.Get(ice).Value, Is.EqualTo(30f), "a statistic added after the modifier still gets it");
            Assert.That(state.Get(strength).Value, Is.EqualTo(10f));

            state.RemoveAll(Source("curse"));
            Assert.That(state.Get(fire).Value, Is.EqualTo(50f));
            Assert.That(state.Get(ice).Value, Is.EqualTo(50f));
        }

        [Test]
        public void A_modifier_aimed_at_a_resource_changes_its_maximum() {
            var health = Resource("Health", 100f);
            var state = State();
            var resource = state.Add(health);

            var applied = state.AddModifier(StatisticTarget.Of(health), Mod(ModifierOperation.Flat, 50f));

            Assert.That(applied, Is.EqualTo(1));
            Assert.That(resource.Maximum.Value, Is.EqualTo(150f));
        }

        [Test]
        public void The_state_raises_changed_and_publishes_on_the_bus() {
            var bus = new EventBus();
            var life = Lifetime.CreateRoot(LifetimeKind.Level);
            var published = new List<StatisticChanged>();
            bus.Subscribe<StatisticChanged>(life, published.Add);
            var state = State(bus);
            var health = state.Add(Resource("Health"));
            var seen = new List<StatisticChange>();
            state.Changed += seen.Add;

            health.Damage(10f, Source("a"));

            Assert.That(seen.Count, Is.EqualTo(1));
            Assert.That(published.Count, Is.EqualTo(1));
            Assert.That(published[0].Entity, Is.EqualTo(UniqueId.FromKey("test.entity")));
            Assert.That(published[0].Change.Current, Is.EqualTo(90f));
            life.End();
        }

        [Test]
        public void Reading_a_value_allocates_nothing() {
            var strength = Value("Strength");
            var state = State();
            var statistic = state.Add(strength);
            statistic.AddModifier(Mod(ModifierOperation.Flat, 5f));

            AllocationAssert.AssertNoAllocations(() => {
                var value = state.Get(strength).Value;
                state.Get(strength).Tick(0.016f);
            });
        }

        // ---- magnitudes that follow a count ----

        [Test]
        public void A_per_stack_modifier_follows_the_stack_count() {
            var strength = Value("Strength", 10f);
            var state = State();
            var statistic = state.Add(strength);
            var modifier = StatisticModifier.FromMagnitude(ModifierOperation.Flat, new PerStackMagnitude(2), Source("poison"), stacks: 1);

            state.AddModifier(StatisticTarget.Of(strength), modifier);
            Assert.That(statistic.Value, Is.EqualTo(12f));

            state.SetStacks(Source("poison"), 3);
            Assert.That(statistic.Value, Is.EqualTo(16f));
        }

        private StatisticSetDefinition SetWith(StatisticEntry[] entries) {
            var set = ScriptableObject.CreateInstance<StatisticSetDefinition>();
            _made.Add(set);
            foreach (var entry in entries) set.Add(entry);
            return set;
        }

        [Test]
        public void A_per_tag_modifier_follows_the_entitys_tags() {
            var strength = Value("Strength", 10f);
            var curse = Tag("Curse");
            using (var game = TestGame.Create()) {
                var definition = ScriptableObject.CreateInstance<EntityDefinition>();
                _made.Add(definition);
                definition.SetStatisticSet(SetWith(new[] { new StatisticEntry(strength) }));
                var model = new EntityModel(UniqueId.FromKey("test.hero"), definition, game.Session.Lifetime, game.Session.Clock,
                    game.Session.Identities, game.Root.Tags, game.Root.Events, game.Session.Entities);
                var modifier = StatisticModifier.FromMagnitude(ModifierOperation.Flat, new PerTagCountMagnitude(TagSet.Of(curse), 5), Source("aura"));
                model.Statistics.AddModifier(StatisticTarget.Of(strength), modifier);
                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(10f));

                model.Tags.Add(curse, Source("hex"));
                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(15f), "a tag arriving raises it");

                model.Tags.Remove(curse, Source("hex"));
                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(10f));
            }
        }

        // ---- on a data-only entity ----

        [Test]
        public void A_data_only_entity_has_working_statistics_from_its_definition() {
            var strength = Value("Strength", 10f);
            var health = Resource("Health", 80f);
            var definition = ScriptableObject.CreateInstance<EntityDefinition>();
            _made.Add(definition);
            definition.SetStatisticSet(SetWith(new[] { new StatisticEntry(strength, 12f), new StatisticEntry(health) }));
            using (var game = TestGame.Create()) {
                var model = new EntityModel(UniqueId.FromKey("test.hero"), definition, game.Session.Lifetime, game.Session.Clock,
                    game.Session.Identities, game.Root.Tags, game.Root.Events, game.Session.Entities);

                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(12f));
                Assert.That(model.Statistics.Get(health).Current, Is.EqualTo(80f));
                model.Statistics.Get(health).Damage(30f);
                Assert.That(model.Statistics.Get(health).Current, Is.EqualTo(50f));
            }
        }

        [Test]
        public void A_set_per_entry_range_clamps_a_value_and_sets_a_resources_minimum_and_maximum() {
            var level = Value("Level", 5f);
            var health = Resource("Health", 100f);
            var state = State();
            state.AddAll(new[] { new StatisticEntry(level, 50f).WithRange(1f, 10f), new StatisticEntry(health).WithRange(10f, 40f) });

            Assert.That(state.Get(level).Value, Is.EqualTo(10f));
            Assert.That(state.Get(health).Minimum, Is.EqualTo(10f));
            Assert.That(state.Get(health).Maximum.Value, Is.EqualTo(40f));
            Assert.That(state.Get(health).Current, Is.EqualTo(40f));
        }

        // ---- traits ----

        [Test]
        public void The_resistance_traits_are_for_value_statistics_only() {
            var fire = Tag("Fire");
            var resourceWithResists = Resource("Shield");
            resourceWithResists.AddTrait(new Resists());
            var valueWithResists = Value("FireResist", 0f, NumberKind.Float);
            var resists = new Resists();
            Set(resists, "_damageType", fire);
            valueWithResists.AddTrait(resists);

            var bad = new List<ValidationIssue>();
            resourceWithResists.Validate(bad);
            var good = new List<ValidationIssue>();
            valueWithResists.Validate(good);

            Assert.That(bad.Exists(issue => issue.Message.Contains("is for a value statistic")), Is.True);
            Assert.That(good.Exists(issue => issue.Severity == ValidationSeverity.Error), Is.False);
        }

        [Test]
        public void A_statistic_definition_accepts_statistic_traits_and_refuses_others() {
            var definition = Value("X");

            Assert.That(definition.Accepts(typeof(Clamped)), Is.True);
            Assert.That(definition.Accepts(typeof(DamageOrder)), Is.True);
            Assert.That(definition.Accepts(typeof(CapabilityTrait)), Is.False);
        }

    }
}
