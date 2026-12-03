using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BBUnity.Entities.Building;
using BBUnity.Identity;
using BBUnity.Support.Validation;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Composition.Tests {

    public class TraitedDefinitionTests {

        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown() {
            foreach (var o in _made) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _made.Clear();
        }

        private T Make<T>() where T : ScriptableObject {
            var instance = ScriptableObject.CreateInstance<T>();
            instance.name = typeof(T).Name;
            _made.Add(instance);
            return instance;
        }

        private TestItemDefinition Item() { return Make<TestItemDefinition>(); }

        private static List<ValidationIssue> Issues(TraitedDefinition d) { return ((IValidatable)d).Validate(); }

        // Not marked [Serializable]: Unity could not save it, and the definition says so.
        private sealed class UnmarkedTrait : ItemTrait { }

        [Test]
        public void A_trait_class_that_is_not_serializable_is_reported_by_the_definition() {
            var item = Item();
            item.AddTrait(new UnmarkedTrait());

            var issues = Issues(item);

            Assert.That(issues.Exists(issue => issue.Severity == ValidationSeverity.Error && issue.Message.Contains("[Serializable]")), Is.True);
        }

        [Test]
        public void Ordinary_traits_add_no_shape_warnings() {
            var item = Item();
            item.AddTrait(new StackTrait());
            item.AddTrait(new WeightedTrait());

            Assert.That(Issues(item), Is.Empty);
        }

        // ---- lookup ----

        [Test]
        public void A_definition_with_no_traits_is_valid_and_has_nothing() {
            var item = Item();
            Assert.That(item.Traits, Is.Empty);
            Assert.That(item.Get<IStackable>(), Is.Null);
            Assert.That(item.Has<IStackable>(), Is.False);
            Assert.That(Issues(item), Is.Empty);
        }

        [Test]
        public void Get_finds_one_provider_by_interface_or_class() {
            var item = Item();
            var stack = new StackTrait { Max = 99 };
            item.AddTrait(stack);
            Assert.That(item.Get<IStackable>(), Is.SameAs(stack));
            Assert.That(item.Get<IStackable>().MaxStack, Is.EqualTo(99));
            Assert.That(item.Get<StackTrait>(), Is.SameAs(stack));
            Assert.That(item.Has<StackTrait>(), Is.True);
            Assert.That(item.Get<IWeighted>(), Is.Null);
        }

        [Test]
        public void Get_with_two_providers_returns_the_first_and_GetAll_returns_both() {
            var item = Item();
            var a = new StackTrait();
            var b = new SecondStackTrait();
            item.AddTrait(a);
            item.AddTrait(b);
            Assert.That(item.Get<IStackable>(), Is.SameAs(a));
            Assert.That(item.GetAll<IStackable>(), Is.EqualTo(new IStackable[] { a, b }));
        }

        [Test]
        public void The_cache_follows_changes_made_through_the_definition() {
            var item = Item();
            Assert.That(item.Get<IStackable>(), Is.Null);
            var stack = new StackTrait();
            item.AddTrait(stack);
            Assert.That(item.Get<IStackable>(), Is.SameAs(stack));
            item.RemoveTrait(stack);
            Assert.That(item.Get<IStackable>(), Is.Null);
        }

        // ---- families ----

        [Test]
        public void An_item_definition_accepts_item_traits_and_rejects_entity_traits() {
            var item = Item();
            Assert.That(item.Accepts(typeof(StackTrait)), Is.True);
            Assert.That(item.Accepts(typeof(OnlyForEntitiesTrait)), Is.False);
            Assert.That(item.Accepts(typeof(OnlyForCharactersTrait)), Is.False);
        }

        [Test]
        public void An_entity_definition_accepts_entity_and_character_traits_and_rejects_item_traits() {
            var entity = Make<EntityDefinition>();
            Assert.That(entity.Accepts(typeof(OnlyForEntitiesTrait)), Is.True);
            Assert.That(entity.Accepts(typeof(OnlyForCharactersTrait)), Is.True);
            Assert.That(entity.Accepts(typeof(CapabilityTrait)), Is.True);
            Assert.That(entity.Accepts(typeof(StackTrait)), Is.False);
        }

        [Test]
        public void TraitFor_offers_a_trait_on_other_kinds_and_TraitForAll_on_every_kind() {
            var item = Item();
            var entity = Make<EntityDefinition>();
            Assert.That(item.Accepts(typeof(WeightedTrait)), Is.True);
            Assert.That(entity.Accepts(typeof(WeightedTrait)), Is.True);
            Assert.That(item.Accepts(typeof(AnywhereTrait)), Is.True);
            Assert.That(entity.Accepts(typeof(AnywhereTrait)), Is.True);
        }

        [Test]
        public void A_root_trait_with_no_attribute_is_not_offered_on_a_family_definition() {
            Assert.That(Item().Accepts(typeof(NoAttributeRootTrait)), Is.False);
        }

        [Test]
        public void Abstract_and_unrelated_types_are_not_accepted() {
            var item = Item();
            Assert.That(item.Accepts(typeof(ItemTrait)), Is.False);
            Assert.That(item.Accepts(typeof(string)), Is.False);
            Assert.That(item.Accepts(null), Is.False);
        }

        [Test]
        public void A_trait_a_kind_does_not_accept_is_reported() {
            var item = Item();
            item.AddTrait(new OnlyForEntitiesTrait());
            var issues = Issues(item);
            Assert.That(issues.Count, Is.EqualTo(1));
            Assert.That(issues[0].Severity, Is.EqualTo(ValidationSeverity.Error));
            Assert.That(issues[0].Message, Does.Contain("OnlyForEntitiesTrait"));
        }

        // ---- conflicts, requirements, contracts, validators ----

        [Test]
        public void Conflicting_traits_are_reported_as_an_error() {
            var item = Item();
            item.AddTrait(new StackTrait());
            item.AddTrait(new UniqueTrait());
            var issues = Issues(item);
            Assert.That(issues.Count, Is.EqualTo(1));
            Assert.That(issues[0].Severity, Is.EqualTo(ValidationSeverity.Error));
            Assert.That(issues[0].Message, Does.Contain("StackTrait").And.Contain("UniqueTrait"));
            Assert.That(issues.HasErrors(), Is.True);
        }

        [Test]
        public void A_missing_required_trait_is_reported_and_adding_it_clears_the_issue() {
            var item = Item();
            item.AddTrait(new EquippableTrait());
            Assert.That(Issues(item).Single().Message, Does.Contain("needs 'ContainableTrait'"));
            item.AddTrait(new ContainableTrait());
            Assert.That(Issues(item), Is.Empty);
        }

        [Test]
        public void Two_traits_providing_one_contract_are_an_error_but_a_plain_interface_is_not_a_contract() {
            var item = Item();
            item.AddTrait(new StackTrait());
            item.AddTrait(new SecondStackTrait());
            var issues = Issues(item);
            Assert.That(issues.Count, Is.EqualTo(1));
            Assert.That(issues[0].Message, Does.Contain("IStackable"));
        }

        [Test]
        public void A_traits_own_validator_sees_the_other_traits() {
            var item = Item();
            item.AddTrait(new NeedsContainerWarningTrait());
            Assert.That(Issues(item).Single().Severity, Is.EqualTo(ValidationSeverity.Warning));
            item.AddTrait(new ContainableTrait());
            Assert.That(Issues(item), Is.Empty);
        }

        [Test]
        public void A_trait_whose_class_no_longer_exists_is_reported() {
            var item = Item();
            var traitsField = typeof(TraitedDefinition).GetField("_traits", BindingFlags.Instance | BindingFlags.NonPublic);
            var list = (TraitList)traitsField.GetValue(item);
            var inner = (List<Trait>)typeof(TraitList).GetField("_traits", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(list);
            inner.Add(null);
            item.InvalidateTraitCache();

            var issues = Issues(item);
            Assert.That(issues.Single().Message, Does.Contain("missing"));
            Assert.That(item.Traits, Is.Empty);
        }

        // ---- the name ----

        private static void SetField(object target, string field, object value) {
            typeof(TraitedDefinition).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        }

        [Test]
        public void The_name_is_the_one_typed_or_else_the_asset_name() {
            var item = Item();
            Assert.That(item.Name, Is.EqualTo(item.name));

            SetField(item, "_name", "Iron Sword");
            Assert.That(item.Name, Is.EqualTo("Iron Sword"));
            Assert.That(item.NameText.SourceText, Is.EqualTo("Iron Sword"));
        }

        [Test]
        public void The_display_name_is_the_name_with_no_table_and_no_translation() {
            var item = Item();
            SetField(item, "_name", "Iron Sword");
            Assert.That(item.DisplayName(null), Is.EqualTo("Iron Sword"));
            Assert.That(item.DisplayName(new BBUnity.Localization.DictionaryTextTable()), Is.EqualTo("Iron Sword"));
        }

        [Test]
        public void The_display_name_uses_a_translation_keyed_by_the_definition_and_the_permanent_text_id() {
            var item = Item();
            SetField(item, "_name", "Iron Sword");
            SetField(item, "_uniqueId", UniqueId.FromKey("test.iron_sword"));
            var text = BBUnity.Localization.LocalizedText.Create(string.Empty);
            SetField(item, "_nameText", text);
            var table = new BBUnity.Localization.DictionaryTextTable().Add("test.iron_sword." + text.TextId, "Espada de hierro");

            Assert.That(item.DisplayName(table), Is.EqualTo("Espada de hierro"));

            SetField(item, "_name", "Steel Sword");
            Assert.That(item.DisplayName(table), Is.EqualTo("Espada de hierro"), "renaming the source text keeps the translation's key");
        }

        // ---- the index ----

        [Test]
        public void Trait_is_an_extension_point_so_trait_types_are_found_through_the_type_index() {
            Assert.That(Attribute.IsDefined(typeof(Trait), typeof(ExtensionPointAttribute)), Is.True);
            using (TypeIndex.Isolate()) {
                TypeIndex.Register(typeof(Trait), typeof(StackTrait), typeof(WeightedTrait));
                Assert.That(TypeIndex.Get<Trait>(), Is.EquivalentTo(new[] { typeof(StackTrait), typeof(WeightedTrait) }));
            }
        }
    }
}
