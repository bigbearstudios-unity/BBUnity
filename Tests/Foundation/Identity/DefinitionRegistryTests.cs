using System.Collections.Generic;
using System.Linq;
using BBUnity.Identity;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BBUnity.Identity.Tests {

    public class DefinitionRegistryTests {

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown() {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private TestDefinition Def(string key, string name = "def") {
            var d = TestDefinition.Create(UniqueId.FromKey(key), name);
            _made.Add(d);
            return d;
        }

        [Test]
        public void Register_find_and_unregister() {
            var registry = new DefinitionRegistry();
            var sword = Def("base.iron_sword");
            Assert.That(registry.Register(sword), Is.True);
            Assert.That(registry.Find(sword.Id), Is.SameAs(sword));
            Assert.That(registry.Find<TestDefinition>(sword.Id), Is.SameAs(sword));
            Assert.That(registry.Count, Is.EqualTo(1));
            Assert.That(registry.Unregister(sword.Id), Is.True);
            Assert.That(registry.Find(sword.Id), Is.Null);
        }

        [Test]
        public void An_unknown_id_returns_nothing_and_does_not_throw() {
            var registry = new DefinitionRegistry();
            Assert.That(registry.Find(UniqueId.FromKey("base.nothing")), Is.Null);
            Assert.That(registry.Find(default), Is.Null);
            Assert.That(registry.SourceOf(UniqueId.FromKey("base.nothing")), Is.Null);
        }

        [Test]
        public void Every_entry_records_its_source() {
            var registry = new DefinitionRegistry();
            var a = Def("base.iron_sword");
            var b = Def("shadowcrypt.iron_sword");
            registry.Register(a);
            registry.Register(b, "shadowcrypt");
            Assert.That(registry.SourceOf(a.Id), Is.EqualTo(DefinitionRegistry.BaseSource));
            Assert.That(registry.SourceOf(b.Id), Is.EqualTo("shadowcrypt"));
            Assert.That(registry.Entries.Select(e => e.Source), Is.EquivalentTo(new[] { "base", "shadowcrypt" }));
        }

        [Test]
        public void Packs_can_use_the_same_key_because_the_prefix_makes_the_ids_differ() {
            var registry = new DefinitionRegistry();
            Assert.That(registry.Register(Def("base.iron_sword")), Is.True);
            Assert.That(registry.Register(Def("shadowcrypt.iron_sword"), "shadowcrypt"), Is.True);
            Assert.That(registry.Count, Is.EqualTo(2));
        }

        [Test]
        public void Removing_a_source_removes_only_its_definitions() {
            var registry = new DefinitionRegistry();
            var kept = Def("base.a");
            var gone1 = Def("pack.a");
            var gone2 = Def("pack.b");
            registry.Register(kept);
            registry.Register(gone1, "pack");
            registry.Register(gone2, "pack");

            Assert.That(registry.RemoveSource("pack"), Is.EqualTo(2));
            Assert.That(registry.Find(kept.Id), Is.SameAs(kept));
            Assert.That(registry.Find(gone1.Id), Is.Null);
            Assert.That(registry.RemoveSource("pack"), Is.EqualTo(0));
        }

        [Test]
        public void A_duplicate_id_is_refused_and_names_both_definitions() {
            var registry = new DefinitionRegistry();
            var first = Def("base.dup", "first");
            var second = Def("base.dup", "second");
            registry.Register(first);
            using (var failures = new FailureCapture()) {
                Assert.That(registry.Register(second), Is.False);
                Assert.That(failures.Messages, Has.Some.Match("first.*second"));
            }
            Assert.That(registry.Find(first.Id), Is.SameAs(first));
        }

        [Test]
        public void Registering_the_same_definition_again_is_harmless_and_can_change_its_source() {
            var registry = new DefinitionRegistry();
            var d = Def("base.a");
            registry.Register(d);
            Assert.That(registry.Register(d, "other"), Is.True);
            Assert.That(registry.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_definition_without_a_saved_id_is_refused() {
            var registry = new DefinitionRegistry();
            var blank = TestDefinition.Create(default);
            _made.Add(blank);
            using (var failures = new FailureCapture()) {
                Assert.That(registry.Register(blank), Is.False);
                Assert.That(failures.Messages, Has.Some.Match("no saved id"));
            }
        }

        [Test]
        public void The_asset_populates_a_registry_with_sources_and_skips_missing_entries() {
            var a = Def("base.a");
            var b = Def("pack.b");
            var asset = ScriptableObject.CreateInstance<DefinitionRegistryAsset>();
            _made.Add(asset);
            asset.SetEntries(new[] {
                new DefinitionRegistryAsset.Entry { Definition = a, Source = "base" },
                new DefinitionRegistryAsset.Entry { Definition = b, Source = "pack" },
                new DefinitionRegistryAsset.Entry { Definition = null, Source = "base" },
            });

            var registry = new DefinitionRegistry();
            Assert.That(asset.Populate(registry), Is.EqualTo(2));
            Assert.That(registry.SourceOf(b.Id), Is.EqualTo("pack"));
        }
    }
}
