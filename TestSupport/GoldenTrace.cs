using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.TestSupport {
    /// <summary>
    /// Records named values per tick and compares the result with a checked-in text file, so a change
    /// in simulation behaviour (a determinism break) shows up as the first tick and channel that differ.
    /// Values are written with round-trip precision and compared exactly; a golden trace is only
    /// meaningful for code that is meant to be bit-for-bit deterministic.
    /// <para>
    /// To create or refresh a golden file, run the test with the environment variable
    /// <c>BBUNITY_UPDATE_GOLDENS=1</c> and review the diff in version control.
    /// </para>
    /// </summary>
    public class GoldenTrace {

        public const string UpdateEnvironmentVariable = "BBUNITY_UPDATE_GOLDENS";
        private const string Header = "# GoldenTrace v1";

        private readonly StringBuilder _text = new StringBuilder();
        private int _tick;

        /// <summary>The tick values are currently recorded against, starting at 0.</summary>
        public int Tick { get { return _tick; } }

        /// <summary>Moves on to the next tick.</summary>
        public void Advance() {
            _tick++;
        }

        public void Record(string channel, int value) {
            Append(channel, value.ToString(CultureInfo.InvariantCulture));
        }

        public void Record(string channel, float value) {
            Append(channel, value.ToString("R", CultureInfo.InvariantCulture));
        }

        public void Record(string channel, bool value) {
            Append(channel, value ? "true" : "false");
        }

        public void Record(string channel, Vector3 value) {
            Record(channel + ".x", value.x);
            Record(channel + ".y", value.y);
            Record(channel + ".z", value.z);
        }

        /// <summary>The recorded trace as text, in the form stored in a golden file.</summary>
        public string ToText() {
            return Header + "\n" + _text;
        }

        /// <summary>
        /// The path of a golden file in a <c>Golden</c> folder next to the calling test source file.
        /// Pass the file name only; the source path is filled in by the compiler.
        /// </summary>
        public static string PathFor(string fileName, [CallerFilePath] string callerFile = "") {
            return Path.Combine(Path.GetDirectoryName(callerFile), "Golden", fileName);
        }

        /// <summary>
        /// Fails unless the trace equals the file at <paramref name="goldenPath"/>. With
        /// <paramref name="update"/> (default: the update environment variable is set) the file is
        /// written instead.
        /// </summary>
        public void AssertMatches(string goldenPath, bool? update = null) {
            bool write = update ?? Environment.GetEnvironmentVariable(UpdateEnvironmentVariable) == "1";
            if (write) {
                Directory.CreateDirectory(Path.GetDirectoryName(goldenPath));
                File.WriteAllText(goldenPath, ToText());
                return;
            }

            if (!File.Exists(goldenPath)) {
                Assert.Fail("No golden trace at " + goldenPath + ". Run with " + UpdateEnvironmentVariable + "=1 to create it.");
            }

            string[] expected = Normalize(File.ReadAllText(goldenPath)).Split('\n');
            string[] actual = Normalize(ToText()).Split('\n');
            int shared = Math.Min(expected.Length, actual.Length);
            for (int i = 0; i < shared; i++) {
                if (expected[i] != actual[i]) {
                    Assert.Fail("Golden trace differs at line " + (i + 1) + " of " + goldenPath
                        + "\n  expected: " + expected[i] + "\n  actual:   " + actual[i]);
                }
            }
            if (expected.Length != actual.Length) {
                Assert.Fail("Golden trace has " + expected.Length + " lines in " + goldenPath
                    + " but " + actual.Length + " were recorded.");
            }
        }

        private static string Normalize(string text) {
            return text.Replace("\r\n", "\n").TrimEnd('\n');
        }

        private void Append(string channel, string value) {
            _text.Append(_tick.ToString(CultureInfo.InvariantCulture)).Append('\t')
                .Append(channel).Append('\t').Append(value).Append('\n');
        }
    }
}
