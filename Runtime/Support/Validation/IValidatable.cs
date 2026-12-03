using System.Collections.Generic;

namespace BBUnity.Support.Validation {
    /// <summary>
    /// Implemented by anything that can say what is wrong with itself (validation lives with the data). The Project
    /// Validator in the editor calls it for every definition and component that implements it; a definition can also call
    /// it at runtime, for example when content is loaded from a pack.
    /// </summary>
    public interface IValidatable {

        /// <summary>Adds an issue to <paramref name="issues"/> for each problem found. Adds nothing when valid.</summary>
        void Validate(List<ValidationIssue> issues);
    }

    public static class ValidatableExtensions {

        /// <summary>The issues of a validatable object, as a new list.</summary>
        public static List<ValidationIssue> Validate(this IValidatable validatable) {
            var issues = new List<ValidationIssue>();
            validatable.Validate(issues);
            return issues;
        }

        /// <summary>True if there is at least one error.</summary>
        public static bool HasErrors(this IEnumerable<ValidationIssue> issues) {
            foreach (var issue in issues) {
                if (issue.Severity == ValidationSeverity.Error) return true;
            }
            return false;
        }
    }
}
