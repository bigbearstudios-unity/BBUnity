using System;
using System.Collections.Generic;
using BBUnity.Diagnostics;

namespace BBUnity.TestSupport {

    /// <summary>
    /// Takes over <see cref="FailureHook"/> while it is alive, so a test that provokes a caught exception or a data error
    /// (a throwing handler, a duplicate id) reads it from <see cref="Messages"/> instead of the console. Disposing puts the
    /// previous hooks back. <c>TestGame</c> holds one.
    /// </summary>
    public sealed class FailureCapture : IDisposable {

        private readonly Action<Exception> _previousOnException;
        private readonly Action<string> _previousOnError;
        private bool _disposed;

        public FailureCapture() {
            _previousOnException = FailureHook.OnException;
            _previousOnError = FailureHook.OnError;
            FailureHook.OnException = exception => Messages.Add(exception.Message);
            FailureHook.OnError = Messages.Add;
        }

        /// <summary>The message of each reported exception and the text of each reported error, in order.</summary>
        public List<string> Messages { get; } = new List<string>();

        public void Dispose() {
            if (_disposed) return;
            _disposed = true;
            FailureHook.OnException = _previousOnException;
            FailureHook.OnError = _previousOnError;
        }
    }
}
