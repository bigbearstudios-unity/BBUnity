using BBUnity.Identity;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Identity.Tests {

    public class UniqueBehaviourTests {

        private IdentityRegistry _registry;
        private IdentityRegistry _previous;
        private readonly System.Collections.Generic.List<GameObject> _made = new System.Collections.Generic.List<GameObject>();

        [SetUp]
        public void SetUp() {
            _previous = IdentityRegistry.Current;
            _registry = new IdentityRegistry();
            IdentityRegistry.Current = _registry;
        }

        [TearDown]
        public void TearDown() {
            IdentityRegistry.Current = _previous;
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        private TestUnique Make(string name = "thing") {
            var go = new GameObject(name);
            go.SetActive(false);
            _made.Add(go);
            return go.AddComponent<TestUnique>();
        }

        [Test]
        public void A_new_component_has_no_id() {
            var unique = Make();
            Assert.That(unique.HasId, Is.False);
            Assert.That(unique.Id.IsValid, Is.False);
        }

        [Test]
        public void An_enabled_component_with_an_id_registers_and_a_disabled_one_unregisters() {
            var unique = Make();
            var id = UniqueId.New();
            unique.AssignId(id);

            unique.gameObject.SetActive(true);
            Assert.That(_registry.Find(id), Is.SameAs(unique));

            unique.gameObject.SetActive(false);
            Assert.That(_registry.Find(id), Is.Null);
        }

        [Test]
        public void Assigning_an_id_while_enabled_registers_it_and_changing_it_moves_the_entry() {
            var unique = Make();
            unique.gameObject.SetActive(true);
            var first = UniqueId.New();
            var second = UniqueId.New();

            unique.AssignId(first);
            Assert.That(_registry.Find(first), Is.SameAs(unique));
            unique.AssignId(second);
            Assert.That(_registry.Find(first), Is.Null);
            Assert.That(_registry.Find(second), Is.SameAs(unique));
        }

        [Test]
        public void A_component_without_an_id_registers_nothing() {
            var unique = Make();
            unique.gameObject.SetActive(true);
            Assert.That(_registry.Count, Is.EqualTo(0));
        }

        [Test]
        public void Two_components_with_one_id_keep_the_first_and_report_the_second() {
            var id = UniqueId.New();
            var a = Make("a");
            var b = Make("b");
            a.AssignId(id);
            b.AssignId(id);
            a.gameObject.SetActive(true);

            using (var failures = new FailureCapture()) {
                b.gameObject.SetActive(true);
                Assert.That(failures.Messages, Has.Some.Match("Duplicate id.*'a'.*'b'"));
            }

            Assert.That(_registry.Find(id), Is.SameAs(a));
            b.gameObject.SetActive(false); // must not remove a's entry
            Assert.That(_registry.Find(id), Is.SameAs(a));
        }

        [Test]
        public void A_destroyed_component_is_not_found() {
            var unique = Make();
            var id = UniqueId.New();
            unique.AssignId(id);
            unique.gameObject.SetActive(true);
            Object.DestroyImmediate(unique.gameObject);
            Assert.That(_registry.Find(id), Is.Null);
        }

        [Test]
        public void The_persistence_mode_defaults_to_none_and_can_be_set() {
            var unique = Make();
            Assert.That(unique.Persistence, Is.EqualTo(PersistenceMode.None));
            unique.Persistence = PersistenceMode.StateOnly;
            Assert.That(unique.Persistence, Is.EqualTo(PersistenceMode.StateOnly));
        }
    }
}
