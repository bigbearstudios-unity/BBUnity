namespace BBUnity.Support.Validation {
    /// <summary>How serious an issue is. An error blocks a build; a warning and an info do not.</summary>
    public enum ValidationSeverity {
        Info,
        Warning,
        Error,
    }
}
