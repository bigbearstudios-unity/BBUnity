using System.Collections.Generic;
using BBUnity.StateMachines.Graphs;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Graphs {

    /// <summary>
    /// The state graph's outline view (Todos 6.8): the graph as an indented list (states, their actions and where each transition goes) above the
    /// ordinary inspector, with the validation problems in red. The canvas comes later (6.9); this is enough to read a graph and author it with the
    /// type pickers the list fields already give.
    /// </summary>
    [CustomEditor(typeof(StateGraphDefinition))]
    public class StateGraphDefinitionEditor : UnityEditor.Editor {

        private readonly List<string> _problems = new List<string>();
        private bool _showOutline = true;

        public override void OnInspectorGUI() {
            var graph = (StateGraphDefinition)target;

            _problems.Clear();
            graph.Validate(_problems);
            if (_problems.Count == 0) {
                EditorGUILayout.HelpBox("The graph is valid.", MessageType.None);
            } else {
                EditorGUILayout.HelpBox(string.Join("\n", _problems), MessageType.Error);
            }

            _showOutline = EditorGUILayout.Foldout(_showOutline, "Outline (the entry state is marked >)", true);
            if (_showOutline) {
                var style = new GUIStyle(EditorStyles.helpBox) { font = EditorStyles.miniFont, richText = false, wordWrap = false };
                EditorGUILayout.LabelField(graph.Outline(), style);
            }

            EditorGUILayout.Space();
            DrawDefaultInspector();
        }
    }
}
