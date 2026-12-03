using System.Collections.Generic;
using System.Linq;
using BBUnity.Conditions;
using BBUnity.Entities;
using BBUnity.Identity;
using BBUnity.Magnitudes;
using BBUnity.Statistics;
using BBUnity.Statistics.Tests;
using BBUnity.Support.Validation;
using BBUnity.Tags;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.StatusEffects.Tests {

    public class StatusEffectTests : StatisticTestBase {

        private static readonly UniqueId Caster = UniqueId.FromKey("test.caster");
        private static readonly UniqueId OtherCaster = UniqueId.FromKey("test.caster2");

        private StatusEffectDefinition Effect(string name, StatusEffectSettings settings, params StatusEffectPart[] parts) {
            var definition = Made(ScriptableObject.CreateInstance<StatusEffectDefinition>());
            definition.name = name;
            Set(definition, "_uniqueId", UniqueId.FromKey("test.effect." + name));
            definition.SetSettings(settings);
            foreach (var part in parts) definition.AddPart(part);
            return definition;
        }

        private static StatusEffectSettings Timed(float seconds) { return new StatusEffectSettings().WithDuration(seconds); }

        // ---- applying and removing ----

        [Test]
        public void An_effect_changes_a_statistic_and_removing_it_leaves_the_entity_as_before() {
            var strength = Value("Strength", 10f);
            var health = Resource("Health", 100f);
            var stunned = Tag("Stunned");
            var effect = Effect("Fury", new StatusEffectSettings().WithTags(default, TagSet.Of(stunned)),
                new ModifierPart(strength, ModifierOperation.Flat, 5f),
                new ModifierPart(health, ModifierOperation.Flat, 50f),
                new TagPart(TagSet.Of(Tag("Raging"))),
                new EffectorPart(health, new RegenerationEffector(1f, 1f)));
            using (var game = TestGame.Create()) {
                var model = Model(game, strength, health);

                var instance = model.StatusEffects.Apply(effect, Caster);
                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(15f));
                Assert.That(model.Statistics.Get(health).Maximum.Value, Is.EqualTo(150f));
                Assert.That(model.Tags.Has(stunned), Is.True);
                Assert.That(model.Statistics.Get(health).HasEffectors, Is.True);

                model.StatusEffects.Remove(instance);

                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(10f));
                Assert.That(model.Statistics.Get(health).Maximum.Value, Is.EqualTo(100f));
                Assert.That(model.Statistics.Get(strength).ModifierCount, Is.EqualTo(0));
                Assert.That(model.Tags.Has(stunned), Is.False);
                Assert.That(model.Statistics.Get(health).HasEffectors, Is.False);
                Assert.That(model.StatusEffects.Active, Is.Empty);
            }
        }

        [Test]
        public void An_application_has_a_runtime_only_id_so_no_string_is_made_for_it() {
            var effect = Effect("Mark", Timed(5f));
            using (var game = TestGame.Create()) {
                var instance = Model(game).StatusEffects.Apply(effect, Caster);

                Assert.That(instance.Id.IsValid, Is.True);
                Assert.That(instance.Id.IsPersistent, Is.False);
                Assert.That(instance.Id.Text, Is.Null);
            }
        }

        [Test]
        public void A_timed_effect_ends_when_its_time_is_up() {
            var strength = Value("Strength", 10f);
            var effect = Effect("Haste", Timed(2f), new ModifierPart(strength, ModifierOperation.Flat, 5f));
            using (var game = TestGame.Create()) {
                var model = Model(game, strength);
                model.StatusEffects.Apply(effect, Caster);

                game.Advance(1.5f);
                Assert.That(model.StatusEffects.Has(effect), Is.True);
                game.Advance(0.6f);

                Assert.That(model.StatusEffects.Has(effect), Is.False);
                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(10f));
            }
        }

        [Test]
        public void An_effect_with_no_duration_lasts_until_it_is_removed() {
            var effect = Effect("Passive", new StatusEffectSettings());
            using (var game = TestGame.Create()) {
                var model = Model(game);
                model.StatusEffects.Apply(effect, Caster);

                game.Advance(30f);

                Assert.That(model.StatusEffects.Has(effect), Is.True);
            }
        }

        [Test]
        public void An_effect_is_blocked_by_a_tag_on_the_entity() {
            var immune = Tag("PoisonImmune");
            var effect = Effect("Poison", Timed(5f).WithBlockedBy(TagQuery.MustHave(immune)));
            using (var game = TestGame.Create()) {
                var model = Model(game);
                model.Tags.Add(immune, Source("ring"));

                Assert.That(model.StatusEffects.Apply(effect, Caster), Is.Null);
                Assert.That(model.StatusEffects.Active, Is.Empty);
            }
        }

        [Test]
        public void Ending_the_entity_removes_its_effects_and_tells_each_part() {
            var effect = Effect("Mark", Timed(5f));
            using (var game = TestGame.Create()) {
                var model = Model(game);
                var removed = 0;
                model.StatusEffects.Removed += instance => removed++;
                model.StatusEffects.Apply(effect, Caster);

                model.Destroy();

                Assert.That(removed, Is.EqualTo(1));
            }
        }

        // ---- stacking ----

        [Test]
        public void Refresh_resets_the_timer_and_keeps_one_instance() {
            var effect = Effect("Slow", Timed(4f).WithStacking(StatusStacking.Refresh));
            using (var game = TestGame.Create()) {
                var model = Model(game);
                var first = model.StatusEffects.Apply(effect, Caster);
                game.Advance(3f);

                var second = model.StatusEffects.Apply(effect, Caster);

                Assert.That(second, Is.SameAs(first));
                Assert.That(model.StatusEffects.Active.Count, Is.EqualTo(1));
                Assert.That(first.Remaining, Is.GreaterThan(3.5f));
            }
        }

        [Test]
        public void Replace_ends_the_old_application_and_starts_a_new_one() {
            var strength = Value("Strength", 10f);
            var effect = Effect("Aura", Timed(4f).WithStacking(StatusStacking.Replace), new ModifierPart(strength, ModifierOperation.Flat, 5f));
            using (var game = TestGame.Create()) {
                var model = Model(game, strength);
                var first = model.StatusEffects.Apply(effect, Caster);

                var second = model.StatusEffects.Apply(effect, Caster);

                Assert.That(second, Is.Not.SameAs(first));
                Assert.That(first.IsRemoved, Is.True);
                Assert.That(model.StatusEffects.Active.Count, Is.EqualTo(1));
                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(15f), "one modifier, not two");
            }
        }

        [Test]
        public void Intensity_stacks_up_to_its_maximum_and_a_per_stack_amount_follows_the_count() {
            var strength = Value("Strength", 10f);
            var effect = Effect("Rage", Timed(10f).WithStacking(StatusStacking.Intensity, StatusStackScope.PerApplier, 3),
                new ModifierPart(strength, ModifierOperation.Flat, new PerStackMagnitude(2f)));
            using (var game = TestGame.Create()) {
                var model = Model(game, strength);
                var changes = 0;
                model.StatusEffects.StacksChanged += instance => changes++;

                var instance = model.StatusEffects.Apply(effect, Caster);
                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(12f));
                model.StatusEffects.Apply(effect, Caster);
                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(14f));
                model.StatusEffects.Apply(effect, Caster);
                model.StatusEffects.Apply(effect, Caster);

                Assert.That(instance.Stacks, Is.EqualTo(3), "capped at the maximum");
                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(16f));
                Assert.That(changes, Is.EqualTo(2));
                Assert.That(model.StatusEffects.Active.Count, Is.EqualTo(1));
            }
        }

        [Test]
        public void Independent_applications_are_separate_instances_with_their_own_timers() {
            var effect = Effect("Bleed", Timed(4f).WithStacking(StatusStacking.Independent));
            using (var game = TestGame.Create()) {
                var model = Model(game);
                var first = model.StatusEffects.Apply(effect, Caster);
                game.Advance(2f);
                var second = model.StatusEffects.Apply(effect, Caster);

                Assert.That(second, Is.Not.SameAs(first));
                Assert.That(model.StatusEffects.Active.Count, Is.EqualTo(2));
                Assert.That(first.Remaining, Is.LessThan(second.Remaining));
            }
        }

        [Test]
        public void Ignore_does_nothing_while_one_is_active() {
            var effect = Effect("Shield", Timed(4f).WithStacking(StatusStacking.Ignore));
            using (var game = TestGame.Create()) {
                var model = Model(game);
                var first = model.StatusEffects.Apply(effect, Caster);

                Assert.That(model.StatusEffects.Apply(effect, Caster), Is.Null);
                Assert.That(model.StatusEffects.Active.Single(), Is.SameAs(first));
            }
        }

        [Test]
        public void Per_applier_scope_keeps_each_casters_effect_separate_and_global_scope_does_not() {
            var perApplier = Effect("PerApplier", Timed(4f).WithStacking(StatusStacking.Refresh, StatusStackScope.PerApplier));
            var global = Effect("Global", Timed(4f).WithStacking(StatusStacking.Refresh, StatusStackScope.Global));
            using (var game = TestGame.Create()) {
                var model = Model(game);

                model.StatusEffects.Apply(perApplier, Caster);
                model.StatusEffects.Apply(perApplier, OtherCaster);
                model.StatusEffects.Apply(global, Caster);
                model.StatusEffects.Apply(global, OtherCaster);

                Assert.That(model.StatusEffects.Active.Count(i => i.Definition == perApplier), Is.EqualTo(2));
                Assert.That(model.StatusEffects.Active.Count(i => i.Definition == global), Is.EqualTo(1));
            }
        }

        // ---- parts ----

        [Test]
        public void A_periodic_part_hurts_the_resource_every_interval_and_stops_when_the_effect_ends() {
            var health = Resource("Health", 100f);
            var effect = Effect("Poison", Timed(3f), new PeriodicPart(health, PeriodicKind.Damage, 1f, 5f));
            using (var game = TestGame.Create()) {
                var model = Model(game, health);
                model.StatusEffects.Apply(effect, Caster);

                game.Advance(2.05f);
                Assert.That(model.Statistics.Get(health).Current, Is.EqualTo(90f).Within(0.01f), "two ticks of 5");

                game.Advance(3f);
                var after = model.Statistics.Get(health).Current;
                game.Advance(3f);

                Assert.That(model.StatusEffects.Has(effect), Is.False);
                Assert.That(model.Statistics.Get(health).Current, Is.EqualTo(after), "nothing after it ended");
            }
        }

        [Test]
        public void A_periodic_amount_that_depends_on_stacks_follows_them() {
            var health = Resource("Health", 100f);
            var effect = Effect("Poison", Timed(10f).WithStacking(StatusStacking.Intensity, StatusStackScope.PerApplier, 3),
                new PeriodicPart(health, PeriodicKind.Damage, 1f, new PerStackMagnitude(3f)));
            using (var game = TestGame.Create()) {
                var model = Model(game, health);
                model.StatusEffects.Apply(effect, Caster);
                model.StatusEffects.Apply(effect, Caster);

                game.Advance(1.05f);

                Assert.That(model.Statistics.Get(health).Current, Is.EqualTo(94f).Within(0.01f), "2 stacks of 3");
            }
        }

        [Test]
        public void A_resource_part_fills_a_resource_when_the_effect_lands() {
            var shield = Resource("Shield", 50f);
            var effect = Effect("ShieldSpell", Timed(10f), new ResourcePart(shield, ResourcePartMode.FillToMaximum));
            using (var game = TestGame.Create()) {
                var model = Model(game, shield);
                model.Statistics.Get(shield).Set(0f);

                model.StatusEffects.Apply(effect, Caster);

                Assert.That(model.Statistics.Get(shield).Current, Is.EqualTo(50f));
            }
        }

        [Test]
        public void An_effector_part_regenerates_while_the_effect_lasts_and_the_tick_sleeps_after() {
            var health = Resource("Health", 100f);
            var effect = Effect("Regen", Timed(2f), new EffectorPart(health, new RegenerationEffector(10f, 1f)));
            using (var game = TestGame.Create()) {
                var model = Model(game, health);
                model.Statistics.Get(health).Damage(50f);
                model.StatusEffects.Apply(effect, Caster);

                game.Advance(1.05f);
                Assert.That(model.Statistics.Get(health).Current, Is.EqualTo(60f).Within(0.01f));
                game.Advance(2f);

                Assert.That(model.StatusEffects.Has(effect), Is.False);
                Assert.That(model.Statistics.NeedsTick, Is.False);
            }
        }

        // ---- removal ----

        [Test]
        public void Removing_by_tag_ends_only_the_effects_that_carry_it() {
            var poison = Tag("Poison");
            var burn = Tag("Burn");
            var poisoned = Effect("Poisoned", Timed(5f).WithTags(TagSet.Of(poison)));
            var burning = Effect("Burning", Timed(5f).WithTags(TagSet.Of(burn)));
            using (var game = TestGame.Create()) {
                var model = Model(game);
                model.StatusEffects.Apply(poisoned, Caster);
                model.StatusEffects.Apply(burning, Caster);

                var removed = model.StatusEffects.RemoveWhere(TagQuery.MustHave(poison));

                Assert.That(removed, Is.EqualTo(1));
                Assert.That(model.StatusEffects.Has(poisoned), Is.False);
                Assert.That(model.StatusEffects.Has(burning), Is.True);
            }
        }

        [Test]
        public void Two_sources_of_one_tag_keep_it_until_both_are_gone() {
            var stunned = Tag("Stunned");
            var effect = Effect("Stun", Timed(5f).WithTags(default, TagSet.Of(stunned)));
            using (var game = TestGame.Create()) {
                var model = Model(game);
                model.Tags.Add(stunned, Source("item"));
                var instance = model.StatusEffects.Apply(effect, Caster);

                model.StatusEffects.Remove(instance);

                Assert.That(model.Tags.Has(stunned), Is.True, "the item still holds it");
            }
        }

        [Test]
        public void A_charged_effect_ends_when_its_charges_are_used() {
            var effect = Effect("Ward", new StatusEffectSettings().WithDuration(0f, 2));
            using (var game = TestGame.Create()) {
                var model = Model(game);
                var instance = model.StatusEffects.Apply(effect, Caster);

                model.StatusEffects.ConsumeCharge(instance);
                Assert.That(instance.IsRemoved, Is.False);
                model.StatusEffects.ConsumeCharge(instance);

                Assert.That(instance.IsRemoved, Is.True);
            }
        }

        [Test]
        public void An_effect_can_end_when_a_condition_passes_such_as_a_stack_count() {
            var effect = Effect("Overload", new StatusEffectSettings().WithStacking(StatusStacking.Intensity, StatusStackScope.PerApplier, 5).EndingWhen(new StackCountAtLeast(2)));
            using (var game = TestGame.Create()) {
                var model = Model(game);
                var instance = model.StatusEffects.Apply(effect, Caster);
                game.Advance(0.5f);
                Assert.That(instance.IsRemoved, Is.False);

                model.StatusEffects.Apply(effect, Caster);
                game.Advance(0.2f);

                Assert.That(instance.IsRemoved, Is.True);
            }
        }

        // ---- resistance ----

        private StatisticDefinition Resistance(string name, float percent, TagDefinition effectTag, StatusResistanceEffects reduces) {
            var trait = new ResistsStatusEffect();
            Set(trait, "_effectTag", effectTag);
            Set(trait, "_reduces", reduces);
            return Value(name, percent, trait);
        }

        [Test]
        public void A_magnitude_resistance_weakens_the_effect() {
            var poison = Tag("Poison");
            var strength = Value("Strength", 10f);
            var resist = Resistance("PoisonResist", 50f, poison, StatusResistanceEffects.Magnitude);
            var effect = Effect("Weakness", Timed(5f).WithTags(TagSet.Of(poison)), new ModifierPart(strength, ModifierOperation.Flat, -10f));
            using (var game = TestGame.Create()) {
                var model = Model(game, strength, resist);

                model.StatusEffects.Apply(effect, Caster);

                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(5f), "half of -10");
            }
        }

        [Test]
        public void A_duration_resistance_shortens_the_effect() {
            var poison = Tag("Poison");
            var resist = Resistance("PoisonResist", 50f, poison, StatusResistanceEffects.Duration);
            var effect = Effect("Poisoned", Timed(10f).WithTags(TagSet.Of(poison)));
            using (var game = TestGame.Create()) {
                var model = Model(game, resist);

                var instance = model.StatusEffects.Apply(effect, Caster);

                Assert.That(instance.Duration, Is.EqualTo(5f));
            }
        }

        [Test]
        public void A_full_chance_resistance_stops_the_effect_and_says_so() {
            var poison = Tag("Poison");
            var resist = Resistance("PoisonResist", 100f, poison, StatusResistanceEffects.Chance);
            var effect = Effect("Poisoned", Timed(10f).WithTags(TagSet.Of(poison)));
            using (var game = TestGame.Create()) {
                var model = Model(game, resist);
                var resisted = 0;
                game.Root.Events.Subscribe<StatusEffectResisted>(game.Root.Lifetime, e => resisted++);

                Assert.That(model.StatusEffects.Apply(effect, Caster), Is.Null);

                Assert.That(resisted, Is.EqualTo(1));
            }
        }

        [Test]
        public void A_resistance_to_another_tag_does_nothing() {
            var poison = Tag("Poison");
            var fire = Tag("Fire");
            var resist = Resistance("FireResist", 100f, fire, StatusResistanceEffects.Chance);
            var effect = Effect("Poisoned", Timed(10f).WithTags(TagSet.Of(poison)));
            using (var game = TestGame.Create()) {
                var model = Model(game, resist);

                Assert.That(model.StatusEffects.Apply(effect, Caster), Is.Not.Null);
            }
        }

        [Test]
        public void An_application_can_scale_the_effects_strength_and_duration() {
            var strength = Value("Strength", 10f);
            var effect = Effect("Boost", Timed(4f), new ModifierPart(strength, ModifierOperation.Flat, 10f));
            using (var game = TestGame.Create()) {
                var model = Model(game, strength);

                var instance = model.StatusEffects.Apply(effect, Caster, new StatusEffectOverrides(durationSeconds: 8f, magnitudeScale: 1.5f));

                Assert.That(model.Statistics.Get(strength).Value, Is.EqualTo(25f));
                Assert.That(instance.Duration, Is.EqualTo(8f));
            }
        }

        // ---- layering ----

        [Test]
        public void A_child_effect_inherits_the_parents_parts_and_can_replace_one() {
            var health = Resource("Health", 100f);
            var poisonPart = new PeriodicPart(health, PeriodicKind.Damage, 1f, 3f);
            var poison = Effect("Poison", Timed(5f), poisonPart);
            var deadly = Effect("DeadlyPoison", Timed(5f));
            deadly.SetParent(poison);
            deadly.OverridePart(poisonPart, new PeriodicPart(health, PeriodicKind.Damage, 1f, 9f));
            using (var game = TestGame.Create()) {
                var plain = Model(game, health);
                var strong = Model(game, health);

                plain.StatusEffects.Apply(poison, Caster);
                strong.StatusEffects.Apply(deadly, Caster);
                game.Advance(1.05f);

                Assert.That(plain.Statistics.Get(health).Current, Is.EqualTo(97f).Within(0.01f));
                Assert.That(strong.Statistics.Get(health).Current, Is.EqualTo(91f).Within(0.01f));
                Assert.That(poison.Parts.Count, Is.EqualTo(1));
                Assert.That(deadly.Parts.Count, Is.EqualTo(1));
            }
        }

        [Test]
        public void A_child_effect_can_add_and_remove_parts() {
            var strength = Value("Strength", 10f);
            var speed = Value("Speed", 10f);
            var slowPart = new ModifierPart(speed, ModifierOperation.Flat, -3f);
            var parent = Effect("Parent", Timed(5f), slowPart);
            var child = Effect("Child", Timed(5f), new ModifierPart(strength, ModifierOperation.Flat, 2f));
            child.SetParent(parent);
            child.RemoveInheritedPart(slowPart);

            Assert.That(child.Parts.Count, Is.EqualTo(1));
            Assert.That(((ModifierPart)child.Parts[0]).Statistic, Is.SameAs(strength));
        }

        [Test]
        public void A_child_inherits_the_parents_settings_unless_it_overrides_them() {
            var parent = Effect("Parent", Timed(8f));
            var inheriting = Effect("Inheriting", Timed(2f));
            inheriting.SetParent(parent);
            inheriting.SetOverrideSettings(false);
            var overriding = Effect("Overriding", Timed(2f));
            overriding.SetParent(parent);
            overriding.SetOverrideSettings(true);

            Assert.That(inheriting.Settings.Duration, Is.EqualTo(8f));
            Assert.That(overriding.Settings.Duration, Is.EqualTo(2f));
        }

        // ---- thresholds ----

        [Test]
        public void A_threshold_can_apply_an_effect_when_it_is_reached() {
            var rage = Effect("Rage", Timed(5f));
            var health = Resource("Health", 100f, new StatisticThresholds(new StatisticThreshold("Wounded", new BelowFraction(0.25f), new StatisticThresholdApplyStatusEffect(rage))));
            using (var game = TestGame.Create()) {
                var model = Model(game, health);

                model.Statistics.Get(health).Damage(50f);
                Assert.That(model.StatusEffects.Has(rage), Is.False);
                model.Statistics.Get(health).Damage(30f);

                Assert.That(model.StatusEffects.Has(rage), Is.True);
                Assert.That(model.StatusEffects.Find(rage).Applier, Is.EqualTo(model.Id), "the entity applied it to itself");
            }
        }

        // ---- validation ----

        [Test]
        public void A_periodic_part_with_no_interval_or_a_missing_override_target_is_reported() {
            var health = Resource("Health", 100f);
            var bad = Effect("Bad", Timed(5f), new PeriodicPart(health, PeriodicKind.Damage, 0f, 1f));
            var parent = Effect("Parent", Timed(5f));
            var child = Effect("Child", Timed(5f));
            child.SetParent(parent);
            var orphan = new TagPart();
            orphan.MarkAsOverride(BBUnity.Composition.ItemId.New());
            child.AddPart(orphan);

            Assert.That(((IValidatable)bad).Validate().Exists(i => i.Severity == ValidationSeverity.Error && i.Message.Contains("interval")), Is.True);
            Assert.That(((IValidatable)child).Validate().Exists(i => i.Message.Contains("nothing to replace")), Is.True);
        }

        [Test]
        public void Intensity_stacking_with_a_maximum_of_one_is_a_warning() {
            var effect = Effect("Odd", Timed(5f).WithStacking(StatusStacking.Intensity, StatusStackScope.PerApplier, 1));

            Assert.That(((IValidatable)effect).Validate().Exists(i => i.Severity == ValidationSeverity.Warning && i.Message.Contains("never stacks")), Is.True);
        }

        [Test]
        public void A_good_effect_has_no_issues() {
            var health = Resource("Health", 100f);
            var effect = Effect("Poison", Timed(5f), new PeriodicPart(health, PeriodicKind.Damage, 1f, 3f), new ModifierPart(health, ModifierOperation.Flat, -5f));

            Assert.That(((IValidatable)effect).Validate(), Is.Empty);
        }
    }
}
