using System;
using UnityEngine;

namespace BBUnity.Diagnostics {
    /// <summary>What the error hook saw: an error log, an assert or an exception that Unity reported.</summary>
    public readonly struct CapturedError {

        public CapturedError(double time, LogType type, string message, string stackTrace) {
            Time = time;
            Type = type;
            Message = message;
            StackTrace = stackTrace;
        }

        public double Time { get; }
        public LogType Type { get; }
        public string Message { get; }
        public string StackTrace { get; }

        /// <summary>True for an exception, which is what an error report is normally taken for.</summary>
        public bool IsException => Type == LogType.Exception;
    }

    /// <summary>
    /// The error capture hook. It listens to Unity's log callback (any thread) and raises <see cref="Captured"/> for
    /// errors, asserts and exceptions, including those from third-party code. De-duplication, reports and the dialog are
    /// built on this later (Diagnostics.md); it only reports what happened. It does not forward plain logs into
    /// <see cref="BBLog"/>, because the Unity console sink would feed them straight back.
    /// </summary>
    public sealed class ErrorCapture : IDisposable {

        private readonly Action<Application.LogCallback> _subscribe;
        private readonly Action<Application.LogCallback> _unsubscribe;
        private bool _installed;

        /// <summary>Listens to Unity's own log callback.</summary>
        public ErrorCapture() : this(callback => Application.logMessageReceivedThreaded += callback, callback => Application.logMessageReceivedThreaded -= callback) { }

        /// <summary>Listens through the given subscription instead of Unity's, so a test can feed it without logging to the console.</summary>
        public ErrorCapture(Action<Application.LogCallback> subscribe, Action<Application.LogCallback> unsubscribe) {
            _subscribe = subscribe ?? throw new ArgumentNullException(nameof(subscribe));
            _unsubscribe = unsubscribe ?? throw new ArgumentNullException(nameof(unsubscribe));
        }

        /// <summary>Raised on the thread that logged. Handlers must be quick and must not throw.</summary>
        public event Action<CapturedError> Captured;

        public bool IsInstalled => _installed;

        public void Install() {
            if (_installed) return;
            _installed = true;
            _subscribe(OnUnityLog);
        }

        public void Dispose() {
            if (!_installed) return;
            _installed = false;
            _unsubscribe(OnUnityLog);
        }

        private void OnUnityLog(string condition, string stackTrace, LogType type) {
            Handle(condition, stackTrace, type);
        }

        /// <summary>The filter and dispatch, separate from the Unity callback so tests can drive it.</summary>
        internal void Handle(string condition, string stackTrace, LogType type) {
            if (type == LogType.Log || type == LogType.Warning) return;
            var handler = Captured;
            if (handler == null) return;
            handler(new CapturedError(LogTime.Now, type, condition, stackTrace));
        }
    }
}
