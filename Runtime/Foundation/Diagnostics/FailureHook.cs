using System;
using UnityEngine;

namespace BBUnity.Diagnostics {
    /// <summary>
    /// Where the Foundation reports a failure it cannot log through <see cref="BBLog"/>: a sink that threw, an event
    /// handler that threw, a duplicate id. Plain logic classes never reach <c>Game</c>, so they report here. The defaults
    /// write to the Unity console; <c>TestGame</c> replaces them so a test that provokes a failure can read it instead.
    /// </summary>
    public static class FailureHook {

        /// <summary>Called with an exception that was caught and must not stop the caller.</summary>
        public static Action<Exception> OnException = DefaultException;

        /// <summary>Called with the text of a data error, such as a duplicate id.</summary>
        public static Action<string> OnError = DefaultError;

        public static void Exception(Exception exception) {
            OnException(exception);
        }

        public static void Error(string message) {
            OnError(message);
        }

        /// <summary>Puts both hooks back to the console.</summary>
        public static void Reset() {
            OnException = DefaultException;
            OnError = DefaultError;
        }

        private static void DefaultException(Exception exception) {
            Debug.LogException(exception);
        }

        private static void DefaultError(string message) {
            Debug.LogError(message);
        }
    }
}
