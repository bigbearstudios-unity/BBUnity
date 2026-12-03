using BBUnity.Identity;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BBUnity.Identity.Tests {

    public class IdentityRegistryTests {

        private sealed class Thing : IIdentified {
            private readonly UniqueId _id;
            private readonly string _name;
            public Thing(UniqueId id, string name = "thing") { _id = id; _name = name; }
            public UniqueId Id => _id;
            public override string ToString() { return _name; }
        }

        [Test]
        public void Register_find_and_unregister() {
            var registry = new IdentityRegistry();
            var id = UniqueId.New();
            var thing = new Thing(id);

            Assert.That(registry.Register(thing), Is.True);
            Assert.That(registry.Find(id), Is.SameAs(thing));
            Assert.That(registry.Contains(id), Is.True);
            Assert.That(registry.Count, Is.EqualTo(1));

            Assert.That(registry.Unregister(thing), Is.True);
            Assert.That(registry.Find(id), Is.Null);
            Assert.That(registry.Unregister(thing), Is.False);
        }

        [Test]
        public void An_unknown_or_blank_id_returns_nothing_and_does_not_throw() {
            var registry = new IdentityRegistry();
            Assert.That(registry.Find(UniqueId.New()), Is.Null);
            Assert.That(registry.Find(default), Is.Null);
            IIdentified found;
            Assert.That(registry.TryFind(UniqueId.FromKey("nope"), out found), Is.False);
            Assert.That(found, Is.Null);
        }

        [Test]
        public void Registering_twice_is_harmless() {
            var registry = new IdentityRegistry();
            var thing = new Thing(UniqueId.New());
            Assert.That(registry.Register(thing), Is.True);
            Assert.That(registry.Register(thing), Is.True);
            Assert.That(registry.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_duplicate_id_is_refused_and_names_both_objects() {
            var registry = new IdentityRegistry();
            var id = UniqueId.FromKey("base.door");
            var first = new Thing(id, "first door");
            var second = new Thing(id, "second door");
            registry.Register(first);

            using (var failures = new FailureCapture()) {
                Assert.That(registry.Register(second), Is.False);
                Assert.That(failures.Messages, Has.Some.Match("first door.*second door"));
            }
            Assert.That(registry.Find(id), Is.SameAs(first));
        }

        [Test]
        public void Unregistering_an_object_that_lost_a_duplicate_leaves_the_owner_in_place() {
            var registry = new IdentityRegistry();
            var id = UniqueId.FromKey("base.door");
            var first = new Thing(id);
            var second = new Thing(id);
            registry.Register(first);
            using (var failures = new FailureCapture()) {
                registry.Register(second);
                Assert.That(failures.Messages, Has.Some.Match("Duplicate id"));
            }
            Assert.That(registry.Unregister(second), Is.False);
            Assert.That(registry.Find(id), Is.SameAs(first));
        }

        [Test]
        public void Runtime_only_ids_are_registered_and_never_equal_a_saved_id() {
            var registry = new IdentityRegistry();
            var runtime = new Thing(UniqueId.RuntimeOnly(5));
            var saved = new Thing(UniqueId.FromKey("base.five"));
            Assert.That(registry.Register(runtime), Is.True);
            Assert.That(registry.Register(saved), Is.True);
            Assert.That(registry.Find(UniqueId.RuntimeOnly(5)), Is.SameAs(runtime));
            Assert.That(registry.Count, Is.EqualTo(2));
        }

        [Test]
        public void Blank_ids_and_null_are_not_registered() {
            var registry = new IdentityRegistry();
            Assert.That(registry.Register(new Thing(default)), Is.False);
            Assert.That(registry.Register(null), Is.False);
            Assert.That(registry.Count, Is.EqualTo(0));
        }

        [Test]
        public void Typed_find_returns_null_for_the_wrong_type() {
            var registry = new IdentityRegistry();
            var id = UniqueId.New();
            registry.Register(new Thing(id));
            Assert.That(registry.Find<Thing>(id), Is.Not.Null);
            Assert.That(registry.Find<ScriptableObjectThing>(id), Is.Null);
        }

        private sealed class ScriptableObjectThing : ScriptableObject, IIdentified {
            public UniqueId Id => default;
        }

        [Test]
        public void Clear_empties_the_registry() {
            var registry = new IdentityRegistry();
            registry.Register(new Thing(UniqueId.New()));
            registry.Clear();
            Assert.That(registry.Count, Is.EqualTo(0));
        }
    }
}
