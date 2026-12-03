using System.Collections.Generic;
using System.Linq;
using BBUnity.Composition;
using BBUnity.Identity;
using BBUnity.Statistics;
using BBUnity.Statistics.Tests;
using BBUnity.Support.Validation;
using BBUnity.Tags;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Combat.Tests {

    /// <summary>Combat actions as traited definitions: the traits and their contracts, layering through a parent, costs, and old assets still reading.</summary>
    public class ActionTraitTests : StatisticTestBase {

        private CombatActionDefinition Action(string name, params ActionTrait[] traits) {
            var action = Made(ScriptableObject.CreateInstance<CombatActionDefinition>());
            action.name = name;
            Set(action, "_uniqueId", UniqueId.FromKey("test.action." + name));
            foreach (var trait in traits) action.AddTrait(trait);
            return action;
        }

        private static List<ValidationIssue> Issues(CombatActionDefinition action) {
            var issues = new List<ValidationIssue>();
            action.Validate(issues);
            return issues;
        }

        [Test]
        public void An_action_carries_only_the_traits_it_needs() {
            var potion = Action("Potion", new Cooldown(2000));

            Assert.That(potion.Cooldown, Is.EqualTo(2000));
            Assert.That(potion.Has<IDealsDamage>(), Is.False);
            Assert.That(potion.DamageEntries, Is.Empty);
            Assert.That(potion.ActionCosts, Is.Empty);
            Assert.That(potion.Requirement.IsEmpty, Is.True);
            Assert.That(Issues(potion), Is.Empty);
        }

        [Test]
        public void The_properties_read_the_traits_through_their_contracts() {
            var fire = Tag("Fire");
            var stunned = Tag("Stunned");
            var health = Resource("Health");
            var mana = Resource("Mana");
            var fireball = Action("Fireball",
                new Cooldown(1500),
                new Costs(new ResourceCost(mana, 20f)),
                new Requirements(new TagQuery(default, default, TagSet.Of(stunned))),
                new CarriesTags(TagSet.Of(fire)),
                new DealsDamage());

            Assert.That(fireball.Cooldown, Is.EqualTo(1500));
            Assert.That(fireball.ActionCosts.Count, Is.EqualTo(1));
            Assert.That(fireball.Requirement.IsEmpty, Is.False);
            Assert.That(fireball.Tags.Tags, Is.EqualTo(new[] { fire }));
            Assert.That(fireball.Has<IDealsDamage>(), Is.True);
        }

        [Test]
        public void A_child_overrides_the_cooldown_and_keeps_everything_else_from_its_parent() {
            var fire = Tag("Fire");
            var fireball = Action("Fireball", new Cooldown(1500), new CarriesTags(TagSet.Of(fire)));
            var greater = Action("Greater Fireball");
            greater.SetParent(fireball);

            Assert.That(greater.Cooldown, Is.EqualTo(1500), "inherited");

            var original = (Cooldown)fireball.Get<IHasCooldown>();
            var replacement = (Cooldown)ItemOverrides.Copy(original);
            greater.OverrideTrait(original, replacement);

            Assert.That(greater.Cooldown, Is.EqualTo(1500), "the copy has the same settings until edited");
            Assert.That(greater.Tags.Tags, Is.EqualTo(new[] { fire }), "the tags still come from the parent");
            Assert.That(greater.OwnTraits.Count, Is.EqualTo(1));
            Assert.That(fireball.Cooldown, Is.EqualTo(1500));
        }

        [Test]
        public void A_second_trait_of_one_contract_is_an_error() {
            var action = Action("Doubled", new Cooldown(100), new Cooldown(200));

            Assert.That(Issues(action).Any(i => i.Severity == ValidationSeverity.Error), Is.True);
        }

        [Test]
        public void A_statistic_trait_cannot_be_added_to_an_action() {
            var action = Action("Wrong");

            Assert.That(action.Accepts(typeof(Cooldown)), Is.True);
            Assert.That(action.Accepts(typeof(Regenerating)), Is.False);
        }

        [Test]
        public void An_old_asset_with_its_values_in_the_hidden_fields_still_reads_them() {
            var fire = Tag("Fire");
            var action = Action("Old");
            Set(action, "_cooldown", 750);
            Set(action, "_tagSet", TagSet.Of(fire));

            Assert.That(action.Cooldown, Is.EqualTo(750));
            Assert.That(action.Tags.Tags, Is.EqualTo(new[] { fire }));
        }

        [Test]
        public void A_trait_wins_over_the_old_field() {
            var action = Action("Both", new Cooldown(100));
            Set(action, "_cooldown", 750);

            Assert.That(action.Cooldown, Is.EqualTo(100));
        }

        // ---- costs ----

        [Test]
        public void A_resource_cost_is_affordable_only_with_enough_above_the_minimum_and_is_spent_once() {
            var mana = Resource("Mana", 50f);
            using (var game = TestGame.Create()) {
                var model = Model(game, mana);
                var cost = new ResourceCost(mana, 30f);
                var source = UniqueId.FromKey("test.user");

                Assert.That(cost.CanAfford(model.Statistics), Is.True);
                Assert.That(model.Statistics.Get(mana).Current, Is.EqualTo(50f), "asking spends nothing");

                cost.Spend(model.Statistics, source);

                Assert.That(model.Statistics.Get(mana).Current, Is.EqualTo(20f));
                Assert.That(cost.CanAfford(model.Statistics), Is.False);
            }
        }
    }
}
