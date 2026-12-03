using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace BBUnity.Editor.Testing {

    /// <summary>
    /// Collects every failed test of the Test Runner's runs so <see cref="TestFailuresWindow"/> can list them and copy
    /// them as one string. A PlayMode run reloads the domain, so the failures are kept in a file under Library and
    /// the callbacks are registered again after each reload. A new run clears the list.
    /// </summary>
    [InitializeOnLoad]
    public static class TestFailureStore {

        private const int MaxFieldLength = 6000;
        private static readonly string FilePath = Path.Combine("Library", "BBUnity", "TestFailures.json");

        [Serializable]
        public class Failure {
            public string TestName;
            public string Status;
            public string Message;
            public string StackTrace;
        }

        [Serializable]
        private class Data {
            public List<Failure> Failures = new List<Failure>();
        }

        private static readonly List<Failure> _failures = new List<Failure>();
        private static TestRunnerApi _api;

        /// <summary>Raised whenever the list changes.</summary>
        public static event Action Changed;

        public static IReadOnlyList<Failure> Failures => _failures;

        static TestFailureStore() {
            Load();
            _api = ScriptableObject.CreateInstance<TestRunnerApi>();
            _api.RegisterCallbacks(new Callbacks());
        }

        public static void Clear() {
            _failures.Clear();
            Save();
            Changed?.Invoke();
        }

        /// <summary>All failures as one block of text, ready to paste.</summary>
        public static string ToText() {
            var text = new StringBuilder();
            text.AppendLine(_failures.Count + " failed test(s)");

            foreach (Failure failure in _failures) {
                text.AppendLine();
                text.AppendLine(failure.TestName);
                text.AppendLine("---");
                if (!string.IsNullOrEmpty(failure.Message)) { text.AppendLine(failure.Message.TrimEnd()); }
                if (!string.IsNullOrEmpty(failure.StackTrace)) {
                    text.AppendLine("---");
                    text.AppendLine(failure.StackTrace.TrimEnd());
                }
            }

            return text.ToString();
        }

        private static string Limit(string value) {
            if (value == null || value.Length <= MaxFieldLength) { return value; }
            return value.Substring(0, MaxFieldLength) + "\n... truncated (" + value.Length + " characters)";
        }

        private static void Load() {
            try {
                if (!File.Exists(FilePath)) { return; }
                var data = JsonUtility.FromJson<Data>(File.ReadAllText(FilePath));
                if (data?.Failures != null) { _failures.AddRange(data.Failures); }
            }
            catch (Exception exception) {
                Debug.LogWarning("BBUnity: the saved test failures could not be read: " + exception.Message);
            }
        }

        private static void Save() {
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, JsonUtility.ToJson(new Data { Failures = _failures }));
            }
            catch (Exception exception) {
                Debug.LogWarning("BBUnity: the test failures could not be saved: " + exception.Message);
            }
        }

        private class Callbacks : ICallbacks {

            public void RunStarted(ITestAdaptor testsToRun) {
                Clear();
            }

            public void RunFinished(ITestResultAdaptor result) { }

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result) {
                if (result.HasChildren) { return; }
                if (result.TestStatus != TestStatus.Failed) { return; }

                _failures.Add(new Failure {
                    TestName = result.FullName,
                    Status = result.ResultState,
                    Message = Limit(result.Message),
                    StackTrace = Limit(result.StackTrace)
                });
                Save();
                Changed?.Invoke();
            }
        }
    }
}
