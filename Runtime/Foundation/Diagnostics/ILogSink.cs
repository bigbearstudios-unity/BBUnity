namespace BBUnity.Diagnostics {
    /// <summary>
    /// A destination for log entries (the Unity console, a log file, an in-memory buffer). A sink may be called
    /// from any thread and must not log through the <see cref="BBLog"/> that called it.
    /// </summary>
    public interface ILogSink {
        void Write(in LogEntry entry);
    }
}
