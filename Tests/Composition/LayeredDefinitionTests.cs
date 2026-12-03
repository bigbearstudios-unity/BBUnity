using System.Collections.Generic;
using System.Linq;
using BBUnity.Support.Validation;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Composition.Tests {

    /// <summary>The Skeleton and Brute example at the definition level: a child names a parent and overrides what differs.</summary>
    public class LayeredDefinitionTests {

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown() {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private TestItemDefinition Item(string name) {
            var item = ScriptableObject.CreateInstance<TestItemDefinition>();
            item.name = name;
            _made.Add(item);
            return item;
        }

        private static List<ValidationIssue> Issues(TraitedDefinition d) { return ((IValidatable)d).Validate(); }

        [Test]
        public void The_brute_inherits_the_skeletons_traits_and_overrides_one_by_id() {
            var skeleton = Item("Skeleton");
            var flinch = new StackTrait { Max = 20 };
            var weight = new WeightedTrait { Kilos = 5f };
            skeleton.AddTrait(flinch);
            skeleton.AddTrait(weight);
            var brute = Item("Brute");
            brute.SetParent(skeleton);
            brute.OverrideTrait(flinch, new StackTrait { Max = 40 });

            Assert.That(skeleton.Get<IStackable>().MaxStack, Is.EqualTo(20));
            Assert.That(brute.Get<IStackable>().MaxStack, Is.EqualTo(40));
            Assert.That(brute.Get<IWeighted>().Weight, Is.EqualTo(5f), "the rest is inherited unchanged");
            Assert.That(brute.Traits.Count, Is.EqualTo(2));
            Assert.That(Issues(brute), Is.Empty);
        }

        [Test]
        public void A_child_adds_its_own_trait_and_the_parent_does_not_gain_it() {
            var skeleton = Item("Skeleton");
            skeleton.AddTrait(new StackTrait());
            var brute = Item("Brute");
            brute.SetParent(skeleton);
            brute.AddTrait(new WeightedTrait());

            Assert.That(brute.Has<IWeighted>(), Is.True);
            Assert.That(skeleton.Has<IWeighted>(), Is.False);
            Assert.That(brute.Traits.Select(t => t.GetType()), Is.EqualTo(new[] { typeof(StackTrait), typeof(WeightedTrait) }));
        }

        [Test]
        public void A_child_can_remove_an_inherited_trait() {
            var skeleton = Item("Skeleton");
            var stack = new StackTrait();
            skeleton.AddTrait(stack);
            skeleton.AddTrait(new WeightedTrait());
            var brute = Item("Brute");
            brute.SetParent(skeleton);
            brute.RemoveInheritedTrait(stack);

            Assert.That(brute.Has<IStackable>(), Is.False);
            Assert.That(brute.Has<IWeighted>(), Is.True);
        }

        [Test]
        public void Changing_the_parent_reaches_the_child_once_the_cache_is_dropped() {
            var skeleton = Item("Skeleton");
            var brute = Item("Brute");
            brute.SetParent(skeleton);
            Assert.That(brute.Has<IStackable>(), Is.False);

            skeleton.AddTrait(new StackTrait());

            Assert.That(brute.Has<IStackable>(), Is.True, "adding to the parent through its API reaches its children");
        }

        [Test]
        public void A_parent_cycle_is_an_error_and_does_not_hang() {
            var a = Item("A");
            var b = Item("B");
            a.SetParent(b);
            b.SetParent(a);
            a.AddTrait(new StackTrait());

            Assert.That(b.Has<IStackable>(), Is.True);
            Assert.That(Issues(b).Any(i => i.Severity == ValidationSeverity.Error && i.Message.Contains("cycle")), Is.True);
        }

        [Test]
        public void A_parent_of_another_kind_is_an_error_and_is_ignored() {
            var item = Item("Item");
            item.AddTrait(new StackTrait());
            var other = ScriptableObject.CreateInstance<BBUnity.Entities.Building.EntityDefinition>();
            _made.Add(other);
            item.SetParent(other);

            Assert.That(Issues(item).Any(i => i.Severity == ValidationSeverity.Error && i.Message.Contains("parent")), Is.True);
            Assert.That(item.Traits.Count, Is.EqualTo(1));
        }

        [Test]
        public void An_override_of_a_trait_the_parent_lost_is_a_warning() {
            var skeleton = Item("Skeleton");
            var stack = new StackTrait();
            skeleton.AddTrait(stack);
            var brute = Item("Brute");
            brute.SetParent(skeleton);
            brute.OverrideTrait(stack, new StackTrait { Max = 1 });
            skeleton.RemoveTrait(stack);

            var warning = Issues(brute).Single();
            Assert.That(warning.Severity, Is.EqualTo(ValidationSeverity.Warning));
            Assert.That(warning.Message, Does.Contain("nothing to replace"));
        }

        [Test]
        public void A_trait_added_through_the_api_gets_an_id_and_a_copied_one_gets_a_new_id() {
            var item = Item("Item");
            var first = new StackTrait();
            item.AddTrait(first);
            Assert.That(first.Id.IsValid, Is.True);

            var copy = new StackTrait();
            copy.UseId(first.Id);
            item.AddTrait(copy);

            Assert.That(copy.Id, Is.Not.EqualTo(first.Id), "two traits in one definition never share an id");
        }

        [Test]
        public void EnsureItemIds_gives_a_missing_id_and_repairs_a_duplicate_and_reports_whether_it_changed_anything() {
            var item = Item("Item");
            var a = new StackTrait();
            var b = new WeightedTrait();
            item.AddTrait(a);
            item.AddTrait(b);
            b.UseId(a.Id);
            Assert.That(item.EnsureItemIds(), Is.True);
            Assert.That(b.Id, Is.Not.EqualTo(a.Id));
            Assert.That(item.EnsureItemIds(), Is.False, "the second run changes nothing");
        }
    }
}
