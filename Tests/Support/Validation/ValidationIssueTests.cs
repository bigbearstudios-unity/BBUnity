using System.Collections.Generic;
using BBUnity.Support.Validation;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Support.Validation.Tests {

    public class ValidationIssueTests {

        private sealed class Subject : IValidatable {
            public string Name = "";
            public int Level = 1;

            public void Validate(List<ValidationIssue> issues) {
                var named = ValidationIssue.From(Validator.NotNullOrWhitespace(Name), ValidationSeverity.Error);
                if (named != null) issues.Add(named.WithFix("Set the name to 'Unnamed'", () => Name = "Unnamed"));
                if (Level > 10) issues.Add(ValidationIssue.Warning("Level is very high."));
            }
        }

        [Test]
        public void A_definition_reports_its_issues_at_runtime() {
            var issues = new Subject { Name = "", Level = 50 }.Validate();
            Assert.That(issues.Count, Is.EqualTo(2));
            Assert.That(issues[0].Severity, Is.EqualTo(ValidationSeverity.Error));
            Assert.That(issues[1].Severity, Is.EqualTo(ValidationSeverity.Warning));
            Assert.That(issues.HasErrors(), Is.True);
        }

        [Test]
        public void A_valid_definition_reports_nothing() {
            var issues = new Subject { Name = "Dracula", Level = 3 }.Validate();
            Assert.That(issues, Is.Empty);
            Assert.That(issues.HasErrors(), Is.False);
        }

        [Test]
        public void From_a_passing_result_is_null_and_from_a_failing_one_carries_its_message() {
            Assert.That(ValidationIssue.From(ValidationResult.Valid), Is.Null);
            var issue = ValidationIssue.From(ValidationResult.Fail("bad"), ValidationSeverity.Warning);
            Assert.That(issue.Message, Is.EqualTo("bad"));
            Assert.That(issue.Severity, Is.EqualTo(ValidationSeverity.Warning));
        }

        [Test]
        public void The_target_is_kept() {
            var go = new GameObject("target");
            try {
                Assert.That(ValidationIssue.Info("note", go).Target, Is.SameAs(go));
            } finally {
                Object.DestroyImmediate(go);
            }
        }

#if UNITY_EDITOR
        [Test]
        public void In_the_editor_a_fix_is_described_and_leaves_the_subject_valid() {
            var subject = new Subject { Name = "" };
            var issues = subject.Validate();
            Assert.That(issues[0].HasFix, Is.True);
            Assert.That(issues[0].FixDescription, Does.Contain("Unnamed"));

            issues[0].Fix();

            Assert.That(subject.Validate(), Is.Empty);
        }
#endif
    }
}
