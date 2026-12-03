using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Testing {

    /// <summary>
    /// Lists every test that failed in the last Test Runner run, with a button that copies all of them to the
    /// clipboard as one string.
    /// </summary>
    public class TestFailuresWindow : EditorWindow {

        private Vector2 _scroll;
        private readonly HashSet<int> _expanded = new HashSet<int>();

        [MenuItem("BBUnity/In Development/Testing/Show All Failures")]
        private static void Open() {
            GetWindow<TestFailuresWindow>("Test Failures");
        }

        private void OnEnable() {
            TestFailureStore.Changed += Repaint;
        }

        private void OnDisable() {
            TestFailureStore.Changed -= Repaint;
        }

        private void OnGUI() {
            IReadOnlyList<TestFailureStore.Failure> failures = TestFailureStore.Failures;

            EditorGUILayout.LabelField(failures.Count + " failed test(s)", EditorStyles.boldLabel);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (failures.Count == 0) {
                EditorGUILayout.HelpBox("No failures recorded. Run tests in the Test Runner and they appear here.", MessageType.Info);
            }

            for (int i = 0; i < failures.Count; i++) {
                TestFailureStore.Failure failure = failures[i];
                bool open = EditorGUILayout.Foldout(_expanded.Contains(i), failure.TestName, true);
                if (open) { _expanded.Add(i); } else { _expanded.Remove(i); }
                if (!open) { continue; }

                EditorGUI.indentLevel++;
                EditorGUILayout.SelectableLabel(failure.Message, EditorStyles.textArea, GUILayout.MinHeight(EditorGUIUtility.singleLineHeight * Mathf.Min(8, CountLines(failure.Message))));
                if (!string.IsNullOrEmpty(failure.StackTrace)) {
                    EditorGUILayout.SelectableLabel(failure.StackTrace, EditorStyles.textArea, GUILayout.MinHeight(EditorGUIUtility.singleLineHeight * Mathf.Min(6, CountLines(failure.StackTrace))));
                }
                EditorGUI.indentLevel--;
            }
            EditorGUILayout.EndScrollView();

            using (new EditorGUILayout.HorizontalScope()) {
                using (new EditorGUI.DisabledScope(failures.Count == 0)) {
                    if (GUILayout.Button("Copy all to clipboard")) {
                        GUIUtility.systemCopyBuffer = TestFailureStore.ToText();
                        ShowNotification(new GUIContent("Copied " + failures.Count + " failure(s)"));
                    }
                    if (GUILayout.Button("Clear", GUILayout.Width(80))) {
                        TestFailureStore.Clear();
                        _expanded.Clear();
                    }
                }
            }
        }

        private static int CountLines(string text) {
            if (string.IsNullOrEmpty(text)) { return 1; }
            int lines = 1;
            foreach (char c in text) { if (c == '\n') { lines++; } }
            return lines;
        }
    }
}
