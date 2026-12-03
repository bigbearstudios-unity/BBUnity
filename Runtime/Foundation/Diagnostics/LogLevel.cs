namespace BBUnity.Diagnostics {
    /// <summary>How serious a log entry is. <see cref="None"/> as a minimum level switches logging off.</summary>
    public enum LogLevel {
        Trace,
        Info,
        Warning,
        Error,
        Fatal,
        None,
    }
}
