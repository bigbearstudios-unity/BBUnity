using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BBUnity.Composition.Tests {

    public class LayerResolverTests {

        private sealed class Piece {
            public ItemId Id;
            public string Label;
            public bool Overrides;
        }

        private sealed class Layer {
            public Layer Parent;
            public readonly List<Piece> Items = new List<Piece>();
            public readonly List<ItemId> Removed = new List<ItemId>();
        }

        private static Piece P(ItemId id, string label, bool overrides = false) { return new Piece { Id = id, Label = label, Overrides = overrides }; }

        private static LayerResolution<Piece> Resolve(Layer layer) {
            return LayerResolver.Resolve(layer, l => l.Parent, l => l.Items, l => l.Removed, p => p.Id, p => p.Overrides);
        }

        private static string[] Labels(LayerResolution<Piece> result) { return result.Items.Select(p => p.Label).ToArray(); }

        [Test]
        public void A_layer_with_no_parent_resolves_to_its_own_items_in_order() {
            var layer = new Layer();
            layer.Items.Add(P(ItemId.New(), "a"));
            layer.Items.Add(P(ItemId.New(), "b"));

            var result = Resolve(layer);

            Assert.That(Labels(result), Is.EqualTo(new[] { "a", "b" }));
            Assert.That(result.Problems, Is.Empty);
        }

        [Test]
        public void A_child_item_with_the_parents_id_replaces_it_in_the_parents_place() {
            var a = ItemId.New();
            var b = ItemId.New();
            var parent = new Layer();
            parent.Items.Add(P(a, "parent a"));
            parent.Items.Add(P(b, "parent b"));
            var child = new Layer { Parent = parent };
            child.Items.Add(P(a, "child a", true));

            Assert.That(Labels(Resolve(child)), Is.EqualTo(new[] { "child a", "parent b" }));
            Assert.That(Labels(Resolve(parent)), Is.EqualTo(new[] { "parent a", "parent b" }), "the parent is unchanged");
        }

        [Test]
        public void A_child_item_with_a_new_id_is_added_after_the_parents_items() {
            var parent = new Layer();
            parent.Items.Add(P(ItemId.New(), "parent"));
            var child = new Layer { Parent = parent };
            child.Items.Add(P(ItemId.New(), "child"));

            Assert.That(Labels(Resolve(child)), Is.EqualTo(new[] { "parent", "child" }));
        }

        [Test]
        public void An_id_in_the_removed_list_drops_the_parents_item() {
            var a = ItemId.New();
            var parent = new Layer();
            parent.Items.Add(P(a, "a"));
            parent.Items.Add(P(ItemId.New(), "b"));
            var child = new Layer { Parent = parent };
            child.Removed.Add(a);

            Assert.That(Labels(Resolve(child)), Is.EqualTo(new[] { "b" }));
        }

        [Test]
        public void Three_layers_apply_from_the_root_down() {
            var a = ItemId.New();
            var root = new Layer();
            root.Items.Add(P(a, "root"));
            var middle = new Layer { Parent = root };
            middle.Items.Add(P(a, "middle", true));
            var leaf = new Layer { Parent = middle };
            leaf.Items.Add(P(ItemId.New(), "leaf"));

            Assert.That(Labels(Resolve(leaf)), Is.EqualTo(new[] { "middle", "leaf" }));
        }

        [Test]
        public void An_item_with_no_id_is_kept_and_cannot_be_replaced() {
            var parent = new Layer();
            parent.Items.Add(P(default(ItemId), "legacy"));
            var child = new Layer { Parent = parent };
            child.Items.Add(P(default(ItemId), "another"));

            Assert.That(Labels(Resolve(child)), Is.EqualTo(new[] { "legacy", "another" }));
        }

        [Test]
        public void A_cycle_is_reported_and_stops_cleanly() {
            var a = new Layer();
            var b = new Layer { Parent = a };
            a.Parent = b;
            a.Items.Add(P(ItemId.New(), "a"));

            var result = Resolve(b);

            Assert.That(result.Problems.Any(p => p.Kind == LayerProblemKind.Cycle), Is.True);
            Assert.That(Labels(result), Is.EqualTo(new[] { "a" }));
        }

        [Test]
        public void A_chain_deeper_than_eight_parents_is_an_error_and_only_the_nearest_eight_apply() {
            var layers = new List<Layer>();
            for (var i = 0; i <= 10; i++) {
                var layer = new Layer { Parent = i == 0 ? null : layers[i - 1] };
                layer.Items.Add(P(ItemId.New(), "layer " + i));
                layers.Add(layer);
            }

            var result = Resolve(layers[10]);

            Assert.That(result.Problems.Any(p => p.Kind == LayerProblemKind.TooDeep), Is.True);
            Assert.That(result.Items.Count, Is.EqualTo(LayerResolver.MaxParents + 1));
            Assert.That(result.Items.Last().Label, Is.EqualTo("layer 10"));
        }

        [Test]
        public void An_override_of_an_id_the_parent_does_not_have_is_reported_and_still_added() {
            var parent = new Layer();
            parent.Items.Add(P(ItemId.New(), "parent"));
            var child = new Layer { Parent = parent };
            child.Items.Add(P(ItemId.New(), "orphan override", true));

            var result = Resolve(child);

            Assert.That(result.Problems.Single().Kind, Is.EqualTo(LayerProblemKind.OverrideHasNothingToReplace));
            Assert.That(Labels(result), Is.EqualTo(new[] { "parent", "orphan override" }));
        }

        [Test]
        public void Removing_an_id_the_parent_does_not_have_is_reported() {
            var child = new Layer { Parent = new Layer() };
            child.Removed.Add(ItemId.New());

            Assert.That(Resolve(child).Problems.Single().Kind, Is.EqualTo(LayerProblemKind.RemovedItemMissing));
        }

        [Test]
        public void A_duplicate_id_inside_one_layer_is_reported_and_the_first_is_used() {
            var a = ItemId.New();
            var layer = new Layer();
            layer.Items.Add(P(a, "first"));
            layer.Items.Add(P(a, "second"));

            var result = Resolve(layer);

            Assert.That(result.Problems.Single().Kind, Is.EqualTo(LayerProblemKind.DuplicateKey));
            Assert.That(Labels(result), Is.EqualTo(new[] { "first" }));
        }

        [Test]
        public void An_id_that_is_both_removed_and_listed_in_one_layer_is_reported() {
            var a = ItemId.New();
            var parent = new Layer();
            parent.Items.Add(P(a, "a"));
            var child = new Layer { Parent = parent };
            child.Removed.Add(a);
            child.Items.Add(P(a, "again", true));

            Assert.That(Resolve(child).Problems.Any(p => p.Kind == LayerProblemKind.RemovedAndListed), Is.True);
        }
    }
}
