using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Diagnostics.Tests {
    public class ErrorCaptureTests {

        [Test]
        public void Errors_asserts_and_exceptions_are_raised_and_plain_logs_are_not() {
            var capture = new ErrorCapture();
            var seen = new List<CapturedError>();
            capture.Captured += seen.Add;

            capture.Handle("info", "", LogType.Log);
            capture.Handle("warn", "", LogType.Warning);
            capture.Handle("error", "at A", LogType.Error);
            capture.Handle("assert", "at B", LogType.Assert);
            capture.Handle("boom", "at C", LogType.Exception);

            Assert.That(seen.ConvertAll(e => e.Message), Is.EqualTo(new[] { "error", "assert", "boom" }));
            Assert.That(seen[2].IsException, Is.True);
            Assert.That(seen[0].IsException, Is.False);
            Assert.That(seen[2].StackTrace, Is.EqualTo("at C"));
        }

        [Test]
        public void Install_is_idempotent_and_dispose_uninstalls() {
            var subscribed = 0;
            var capture = new ErrorCapture(c => subscribed++, c => subscribed--);
            capture.Install();
            capture.Install();
            Assert.That(subscribed, Is.EqualTo(1));
            Assert.That(capture.IsInstalled, Is.True);
            capture.Dispose();
            capture.Dispose();
            Assert.That(capture.IsInstalled, Is.False);
            Assert.That(subscribed, Is.EqualTo(0));
        }

        [Test]
        public void An_installed_hook_hears_unitys_callback_and_stops_after_dispose() {
            Application.LogCallback callback = null;
            var capture = new ErrorCapture(c => callback = c, c => { if (callback == c) callback = null; });
            var seen = new List<CapturedError>();
            capture.Captured += seen.Add;

            capture.Install();
            Assert.That(callback, Is.Not.Null);
            callback("an error", "at A", LogType.Error);
            callback("just info", "", LogType.Log);
            Assert.That(seen.ConvertAll(e => e.Message), Is.EqualTo(new[] { "an error" }));

            capture.Dispose();
            Assert.That(callback, Is.Null);
        }
    }
}
