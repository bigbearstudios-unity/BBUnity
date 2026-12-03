using System;
using System.Collections.Generic;
using System.Linq;
using BBUnity.Support.Validation;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Composition.Tests {

    public class DataItemTests {

        private sealed class Counter { public int Count; }

        // A worked data and instance pair, the way an author writes one.
        [Serializable]
        private sealed class Tally : DataItem<Counter, int> {
            [SerializeField] private int _step = 1;
            public int Step { get { return _step; } set { _step = value; } }
            protected override Counter Create(int start) { return new Counter { Count = start }; }
            public override void Validate(ItemValidationContext context, List<ValidationIssue> issues) {
                if (_step <= 0) issues.Add(ValidationIssue.Error("The step of '" + context.OwnerName + "' must be above zero.", context.Owner));
            }
        }

        [Serializable] private sealed class ReturnsNull : DataItem<Counter, int> { protected override Counter Create(int context) { return null; } }

        private sealed class NotMarkedSerializable : LayerItem { }

        [Serializable] private sealed class NeedsArguments : LayerItem { public NeedsArguments(int x) { } }

        [Serializable] private sealed class HoldsADictionary : LayerItem { [SerializeField] private Dictionary<string, int> _map = new Dictionary<string, int>(); public int Count { get { return _map.Count; } } }

        [Serializable] private sealed class HoldsAnInterface : LayerItem { [SerializeField] private IDisposable _thing; public IDisposable Thing { get { return _thing; } } }

        private ScriptableObject _owner;

        [SetUp]
        public void SetUp() { _owner = ScriptableObject.CreateInstance<TestItemDefinition>(); _owner.name = "Owner"; }

        [TearDown]
        public void TearDown() { UnityEngine.Object.DestroyImmediate(_owner); }

        private List<ValidationIssue> Check(LayerItem item) {
            var issues = new List<ValidationIssue>();
            ItemValidator.Validate(item, _owner, issues);
            return issues;
        }

        [Test]
        public void The_instance_is_made_from_the_data_and_holds_the_state_the_data_never_does() {
            var data = new Tally { Step = 3 };

            var first = data.CreateInstance(10);
            var second = data.CreateInstance(20);
            first.Count += data.Step;

            Assert.That(first.Count, Is.EqualTo(13));
            Assert.That(second.Count, Is.EqualTo(20), "each owner has its own instance");
        }

        [Test]
        public void A_create_that_returns_null_is_a_clear_error_naming_the_class() {
            var exception = Assert.Throws<InvalidOperationException>(() => new ReturnsNull().CreateInstance(0));

            Assert.That(exception.Message, Does.Contain("ReturnsNull"));
            Assert.That(exception.Message, Does.Contain("Counter"));
        }

        [Test]
        public void A_well_formed_item_with_an_id_has_no_issues() {
            var item = new Tally();
            item.EnsureId();

            Assert.That(Check(item), Is.Empty);
        }

        [Test]
        public void The_items_own_validation_runs_too() {
            var item = new Tally { Step = 0 };
            item.EnsureId();

            var issue = Check(item).Single();
            Assert.That(issue.Severity, Is.EqualTo(ValidationSeverity.Error));
            Assert.That(issue.Message, Does.Contain("Owner"));
        }

        [Test]
        public void An_item_without_an_id_is_a_warning() {
            var issue = Check(new Tally()).Single();

            Assert.That(issue.Severity, Is.EqualTo(ValidationSeverity.Warning));
            Assert.That(issue.Message, Does.Contain("no id"));
        }

        [Test]
        public void A_class_not_marked_serializable_is_an_error() {
            var item = new NotMarkedSerializable();
            item.EnsureId();

            Assert.That(Check(item).Any(i => i.Severity == ValidationSeverity.Error && i.Message.Contains("[Serializable]")), Is.True);
        }

        [Test]
        public void A_class_without_a_parameterless_constructor_is_an_error() {
            var item = new NeedsArguments(1);
            item.EnsureId();

            Assert.That(Check(item).Any(i => i.Severity == ValidationSeverity.Error && i.Message.Contains("constructor")), Is.True);
        }

        [Test]
        public void A_saved_field_unity_cannot_save_is_a_warning() {
            var dictionary = new HoldsADictionary();
            dictionary.EnsureId();
            var thing = new HoldsAnInterface();
            thing.EnsureId();

            Assert.That(Check(dictionary).Single().Message, Does.Contain("_map"));
            Assert.That(Check(thing).Single().Message, Does.Contain("_thing"));
        }

        [Test]
        public void A_missing_item_is_skipped() {
            Assert.That(Check(null), Is.Empty);
        }
    }
}
