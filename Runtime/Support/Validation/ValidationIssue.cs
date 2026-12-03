using System;
using UnityEngine;

namespace BBUnity.Support.Validation {

    /// <summary>
    /// One thing that is wrong, or worth knowing, about a definition or component: a severity, a message, the object
    /// it is about and, in the editor, an optional fix. A definition reports its own issues at runtime through
    /// <see cref="IValidatable"/>, so this lives in the runtime assembly; the Project Validator and the Fix button are editor code.
    /// </summary>
    public sealed class ValidationIssue {

        public ValidationIssue(ValidationSeverity severity, string message, UnityEngine.Object target = null) {
            Severity = severity;
            Message = message ?? string.Empty;
            Target = target;
        }

        public ValidationSeverity Severity { get; }

        public string Message { get; }

        /// <summary>The asset or component the issue is about, so the editor can select it. May be null.</summary>
        public UnityEngine.Object Target { get; }

        public static ValidationIssue Error(string message, UnityEngine.Object target = null) {
            return new ValidationIssue(ValidationSeverity.Error, message, target);
        }

        public static ValidationIssue Warning(string message, UnityEngine.Object target = null) {
            return new ValidationIssue(ValidationSeverity.Warning, message, target);
        }

        public static ValidationIssue Info(string message, UnityEngine.Object target = null) {
            return new ValidationIssue(ValidationSeverity.Info, message, target);
        }

        /// <summary>An issue from a failed <see cref="ValidationResult"/>. Returns null for a passing result.</summary>
        public static ValidationIssue From(ValidationResult result, ValidationSeverity severity = ValidationSeverity.Error, UnityEngine.Object target = null) {
            return result.IsValid ? null : new ValidationIssue(severity, result.Message, target);
        }

#if UNITY_EDITOR
        /// <summary>What the fix will change, shown on the Fix button. Editor only.</summary>
        public string FixDescription { get; private set; }

        /// <summary>The fix, or null if there is none. Editor only; a player build has no fixes.</summary>
        public Action Fix { get; private set; }

        public bool HasFix => Fix != null;
#endif

        /// <summary>
        /// Attaches a fix and says what it will change. In a player build this does nothing, so a definition can call it
        /// without <c>#if</c>. The fix must leave the target valid: validating again afterwards gives no issue.
        /// </summary>
        public ValidationIssue WithFix(string description, Action fix) {
#if UNITY_EDITOR
            FixDescription = description;
            Fix = fix;
#endif
            return this;
        }

        public override string ToString() {
            return Severity + ": " + Message;
        }
    }
}
