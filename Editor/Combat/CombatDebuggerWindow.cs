using System.Collections.Generic;
using BBUnity.Combat.Log;
using BBUnity.Entities;
using BBUnity.Identity;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Combat {

    /// <summary>
    /// Shows what the combat log and the hit traces hold while the game runs: the last hits on or by the selected entity with the reason for each
    /// number ("why did that do 3 damage?"), the newest lines of the log and the counters of the entities being tracked. Select an entity in the scene
    /// (or leave nothing selected to see every hit). It reads the session's log and changes nothing.
    /// </summary>
    public class CombatDebuggerWindow : EditorWindow {

        private const int LinesShown = 20;

        private Vector2 _scroll;
        private readonly List<HitTrace> _traces = new List<HitTrace>();
        private readonly List<CombatLogEntry> _entries = new List<CombatLogEntry>();

        [MenuItem("BBUnity/In Development/Combat/Combat Debugger")]
        private static void Open() {
            GetWindow<CombatDebuggerWindow>("Combat Debugger");
        }

        private void OnEnable() { EditorApplication.update += Repaint; }

        private void OnDisable() { EditorApplication.update -= Repaint; }

        private void OnGUI() {
            if (!Application.isPlaying || !Game.HasSession) {
                EditorGUILayout.HelpBox("Enter play mode: the combat log lives in the play session.", MessageType.Info);
                return;
            }

            var log = Game.Session.CombatLog;
            var selected = SelectedEntity();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.LabelField(selected != null ? "Hits on or by " + selected.name : "Every hit (select an entity to narrow it)", EditorStyles.boldLabel);
            _traces.Clear();
            if (selected != null && selected.Model != null) {
                log.TracesFor(selected.Model.Id, _traces, 8);
            } else {
                for (var i = log.TraceCount - 1; i >= 0 && _traces.Count < 8; i--) _traces.Add(log.TraceAt(i));
            }
            if (_traces.Count == 0) EditorGUILayout.LabelField("No hit traces yet (they are kept in the editor and development builds only).");
            foreach (var trace in _traces) EditorGUILayout.HelpBox(trace.Describe().TrimEnd(), trace.Outcome == HitTraceOutcome.Landed ? MessageType.None : MessageType.Warning);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Log (newest last)", EditorStyles.boldLabel);
            _entries.Clear();
            log.CopyTo(_entries, LinesShown);
            foreach (var entry in _entries) EditorGUILayout.LabelField(Line(entry), EditorStyles.miniLabel);

            if (selected != null && selected.Model != null && log.IsTracked(selected.Model.Id)) {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Counters of " + selected.name + " (encounter / run / session)", EditorStyles.boldLabel);
                foreach (CombatStat stat in System.Enum.GetValues(typeof(CombatStat))) {
                    EditorGUILayout.LabelField(stat.ToString(),
                        log.Of(selected.Model.Id, CombatScope.Encounter).Get(stat) + "  /  " + log.Of(selected.Model.Id, CombatScope.Run).Get(stat) + "  /  " + log.Of(selected.Model.Id, CombatScope.Session).Get(stat));
                }
                EditorGUILayout.LabelField("Combo now", log.ComboOf(selected.Model.Id).ToString());
            }
            EditorGUILayout.EndScrollView();
        }

        private static Entity SelectedEntity() {
            var go = Selection.activeGameObject;
            return go != null ? go.GetComponentInParent<Entity>() : null;
        }

        private static string Line(CombatLogEntry entry) {
            var text = entry.Time.ToString("0.00") + "  " + entry.Kind + "  " + Name(entry.Source) + " -> " + Name(entry.Target);
            if (entry.Kind == CombatLogKind.Hit) text += "  " + entry.Dealt.ToString("0.##") + " (raw " + entry.Raw.ToString("0.##") + ")" + (entry.Flags != CombatLogFlags.None ? "  " + entry.Flags : string.Empty);
            if (entry.Kind == CombatLogKind.Refused) text += "  " + entry.Refusal;
            if (entry.Kind == CombatLogKind.Healed) text += "  +" + entry.Dealt.ToString("0.##");
            return text;
        }

        private static string Name(UniqueId id) {
            if (!id.IsValid) return "-";
            var model = Game.Session.Identities.Find<EntityModel>(id);
            return model != null && model.View != null ? model.View.name : id.ToString();
        }
    }
}
