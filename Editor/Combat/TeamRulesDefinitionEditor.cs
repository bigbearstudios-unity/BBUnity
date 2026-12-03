using System.Collections.Generic;
using BBUnity.Combat;
using BBUnity.Editor.Toolkit;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Combat {

    /// <summary>
    /// The inspector of the team rules: the defaults, then the relation matrix. Teams run across and down; each cell above the diagonal
    /// (and on it, for a team toward itself) sets the pair's relation and whether hits between them are always allowed or always refused.
    /// A cell left on "default" has no row, so it follows the defaults above. A pair is the same pair in either order, so only one half is shown.
    /// </summary>
    [CustomEditor(typeof(TeamRulesDefinition))]
    public class TeamRulesDefinitionEditor : UnityEditor.Editor {

        private const string Default = "Default";

        private VisualElement _root;

        public override VisualElement CreateInspectorGUI() {
            _root = new VisualElement();
            Populate();
            return _root;
        }

        private void Populate() {
            _root.Clear();
            serializedObject.Update();

            _root.Add(InspectorElements.CreateHeading("Teams and defaults"));
            var box = InspectorElements.CreateFieldBox();
            box.Add(InspectorElements.CreateDefault(serializedObject, "m_Script", "_rows"));
            _root.Add(box);
            _root.Bind(serializedObject);

            _root.Add(InspectorElements.CreateHeading("Relation matrix"));
            _root.Add(InspectorElements.CreateHint("Rows are what the team on the left is to the team across. A cell on Default has no row. Add teams above to grow the matrix."));
            _root.Add(BuildMatrix((TeamRulesDefinition)target));
        }

        private VisualElement BuildMatrix(TeamRulesDefinition rules) {
            var teams = new List<TeamDefinition>();
            foreach (var team in rules.Teams) if (team != null) teams.Add(team);
            foreach (var row in rules.Rows) {
                if (row.A != null && !teams.Contains(row.A)) teams.Add(row.A);
                if (row.B != null && !teams.Contains(row.B)) teams.Add(row.B);
            }

            var grid = InspectorElements.CreateBox();
            if (teams.Count == 0) {
                grid.Add(new Label("No teams yet."));
                return grid;
            }

            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.Add(Cell(string.Empty, 110));
            foreach (var team in teams) header.Add(Cell(team.Name, 150, true));
            grid.Add(header);

            for (var i = 0; i < teams.Count; i++) {
                var line = new VisualElement();
                line.style.flexDirection = FlexDirection.Row;
                line.style.alignItems = Align.Center;
                line.Add(Cell(teams[i].Name, 110, true));
                for (var j = 0; j < teams.Count; j++) {
                    line.Add(j < i ? Cell(string.Empty, 150) : BuildCell(rules, teams[i], teams[j]));
                }
                grid.Add(line);
            }
            return grid;
        }

        private static Label Cell(string text, float width, bool bold = false) {
            var label = new Label(text);
            label.style.width = width;
            label.style.flexShrink = 0;
            if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
            return label;
        }

        private VisualElement BuildCell(TeamRulesDefinition rules, TeamDefinition a, TeamDefinition b) {
            TeamRelationRow row = null;
            foreach (var candidate in rules.Rows) {
                if ((candidate.A == a && candidate.B == b) || (candidate.A == b && candidate.B == a)) { row = candidate; break; }
            }

            var holder = new VisualElement();
            holder.style.width = 150;
            holder.style.flexShrink = 0;

            var choices = new List<string> { Default, nameof(Relation.Hostile), nameof(Relation.Neutral), nameof(Relation.Friendly) };
            var relation = new DropdownField(choices, row == null ? 0 : choices.IndexOf(row.Relation.ToString()));
            relation.tooltip = "How " + a.Name + " and " + b.Name + " stand toward each other.";
            holder.Add(relation);

            var permission = new EnumField(row != null ? row.Damage : PairPermission.Inherit);
            permission.tooltip = "Whether a hit between these teams is always allowed or always refused, over the friendly fire settings.";
            permission.SetEnabled(row != null && row.Relation != Relation.Hostile);
            holder.Add(permission);

            relation.RegisterValueChangedCallback(change => {
                Apply(rules, a, b, change.newValue, row != null ? row.Damage : PairPermission.Inherit);
            });
            permission.RegisterValueChangedCallback(change => {
                Apply(rules, a, b, row != null ? row.Relation.ToString() : Default, (PairPermission)change.newValue);
            });
            return holder;
        }

        private void Apply(TeamRulesDefinition rules, TeamDefinition a, TeamDefinition b, string relationName, PairPermission damage) {
            Undo.RecordObject(rules, "Change Team Relation");
            if (relationName == Default) {
                rules.RemoveRow(a, b);
            } else {
                var relation = (Relation)System.Enum.Parse(typeof(Relation), relationName);
                rules.SetRow(a, b, relation, relation == Relation.Hostile ? PairPermission.Inherit : damage);
            }
            EditorUtility.SetDirty(rules);
            Populate();
        }
    }
}
