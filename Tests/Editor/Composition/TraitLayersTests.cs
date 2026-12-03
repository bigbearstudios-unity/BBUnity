using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Composition.Tests;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Editor.Composition.Tests {

    public class TraitLayersTests {

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown() {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private TestItemDefinition Item() {
            var item = ScriptableObject.CreateInstance<TestItemDefinition>();
            _made.Add(item);
            return item;
        }

        private TestItemDefinition ChildOf(TestItemDefinition parent) {
            var child = Item();
            child.SetParent(parent);
            return child;
        }

        [Test]
        public void A_definition_without_a_parent_shows_only_its_own_traits() {
            var item = Item();
            item.AddTrait(new StackTrait());

            var rows = TraitLayers.Build(item);

            Assert.That(rows.Count, Is.EqualTo(1));
            Assert.That(rows[0].State, Is.EqualTo(TraitLayerState.Own));
        }

        [Test]
        public void The_parents_traits_show_as_inherited_and_the_childs_own_as_own() {
            var parent = Item();
            parent.AddTrait(new StackTrait());
            var child = ChildOf(parent);
            child.AddTrait(new WeightedTrait());

            var rows = TraitLayers.Build(child);

            Assert.That(rows.Count, Is.EqualTo(2));
            Assert.That(rows[0].State, Is.EqualTo(TraitLayerState.Inherited));
            Assert.That(rows[1].State, Is.EqualTo(TraitLayerState.Own));
        }

        [Test]
        public void Overriding_copies_the_trait_with_its_id_and_shows_it_once_as_overridden() {
            var parent = Item();
            var original = new StackTrait { Max = 20 };
            parent.AddTrait(original);
            var child = ChildOf(parent);

            var copy = (StackTrait)TraitLayers.Override(child, original);
            copy.Max = 5;

            var rows = TraitLayers.Build(child);
            Assert.That(rows.Count, Is.EqualTo(1));
            Assert.That(rows[0].State, Is.EqualTo(TraitLayerState.Overridden));
            Assert.That(copy.Id, Is.EqualTo(original.Id));
            Assert.That(child.Get<StackTrait>().Max, Is.EqualTo(5));
            Assert.That(parent.Get<StackTrait>().Max, Is.EqualTo(20), "the parent is untouched");
        }

        [Test]
        public void Reverting_to_the_parent_brings_the_inherited_trait_back() {
            var parent = Item();
            var original = new StackTrait { Max = 20 };
            parent.AddTrait(original);
            var child = ChildOf(parent);
            var copy = TraitLayers.Override(child, original);

            TraitLayers.RevertToParent(child, copy);

            var rows = TraitLayers.Build(child);
            Assert.That(rows.Count, Is.EqualTo(1));
            Assert.That(rows[0].State, Is.EqualTo(TraitLayerState.Inherited));
            Assert.That(child.Get<StackTrait>().Max, Is.EqualTo(20));
        }

        [Test]
        public void Removing_an_inherited_trait_shows_it_as_removed_and_restoring_brings_it_back() {
            var parent = Item();
            var original = new StackTrait();
            parent.AddTrait(original);
            var child = ChildOf(parent);

            TraitLayers.RemoveInherited(child, original);
            Assert.That(TraitLayers.Build(child)[0].State, Is.EqualTo(TraitLayerState.Removed));
            Assert.That(child.Has<StackTrait>(), Is.False);

            TraitLayers.RestoreInherited(child, original);
            Assert.That(TraitLayers.Build(child)[0].State, Is.EqualTo(TraitLayerState.Inherited));
            Assert.That(child.Has<StackTrait>(), Is.True);
        }

        [Test]
        public void An_override_whose_parent_trait_is_gone_shows_as_own() {
            var parent = Item();
            var original = new StackTrait();
            parent.AddTrait(original);
            var child = ChildOf(parent);
            TraitLayers.Override(child, original);

            parent.RemoveTrait(original);

            var rows = TraitLayers.Build(child);
            Assert.That(rows.Count, Is.EqualTo(1));
            Assert.That(rows[0].State, Is.EqualTo(TraitLayerState.Own));
        }

        [Test]
        public void A_copy_keeps_nested_items_and_their_ids() {
            var parent = Item();
            var thresholds = new BBUnity.Statistics.Regenerating(new BBUnity.Statistics.RegenerationEffector());
            parent.AddTrait(thresholds);
            var nested = new List<LayerItem>();
            thresholds.AddNestedItems(nested);

            var copy = (BBUnity.Statistics.Regenerating)TraitLayers.Copy(thresholds);

            var copiedNested = new List<LayerItem>();
            copy.AddNestedItems(copiedNested);
            Assert.That(copiedNested.Count, Is.EqualTo(1), "the effector list survives the copy");
            Assert.That(copiedNested[0].Id, Is.EqualTo(nested[0].Id));
            Assert.That(copiedNested[0], Is.Not.SameAs(nested[0]), "it is a copy, not the same object");
        }
    }
}
