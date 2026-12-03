using System.Collections.Generic;
using BBUnity.Identity;

namespace BBUnity.Combat {

    /// <summary>
    /// The relation matrix as the game reads it: the rows of one or more <see cref="TeamRulesDefinition"/>s merged. The first definition
    /// gives the defaults. Rows are added, never replaced: when two definitions give the same pair a different relation or permission,
    /// the earlier one stays and the clash is listed in <see cref="Problems"/> (a pack cannot silently overwrite another). Plain logic;
    /// it holds no scene objects.
    /// </summary>
    public sealed class TeamRules {

        private struct Pair : System.IEquatable<Pair> {
            private readonly UniqueId _low;
            private readonly UniqueId _high;

            public Pair(TeamDefinition a, TeamDefinition b) {
                var left = a.Id;
                var right = b.Id;
                // Either order is the same pair.
                if (string.CompareOrdinal(left.ToString(), right.ToString()) <= 0) { _low = left; _high = right; } else { _low = right; _high = left; }
            }

            public bool Equals(Pair other) { return _low.Equals(other._low) && _high.Equals(other._high); }
            public override bool Equals(object obj) { return obj is Pair other && Equals(other); }
            public override int GetHashCode() { return _low.GetHashCode() * 397 ^ _high.GetHashCode(); }
        }

        private readonly Dictionary<Pair, TeamRelationRow> _rows = new Dictionary<Pair, TeamRelationRow>();
        private readonly List<string> _problems = new List<string>();

        private Relation _differentTeams = Relation.Hostile;
        private Relation _sameTeam = Relation.Friendly;
        private Relation _unaffiliated = Relation.Neutral;
        private bool _neutralsCanBeHit = true;

        /// <summary>The built-in rules: different teams are hostile, a team is friendly to itself, no team is neutral.</summary>
        public TeamRules() { }

        public static TeamRules Build(IEnumerable<TeamRulesDefinition> definitions) {
            var rules = new TeamRules();
            var first = true;
            foreach (var definition in definitions) {
                if (definition == null) continue;
                if (first) {
                    rules._differentTeams = definition.DifferentTeams;
                    rules._sameTeam = definition.SameTeam;
                    rules._unaffiliated = definition.Unaffiliated;
                    rules._neutralsCanBeHit = definition.NeutralsCanBeHit;
                    first = false;
                }
                foreach (var row in definition.Rows) rules.AddRow(row, definition.name);
            }
            return rules;
        }

        /// <summary>The clashes found while merging, one line each. Empty when the definitions agree.</summary>
        public IReadOnlyList<string> Problems => _problems;

        public bool NeutralsCanBeHit => _neutralsCanBeHit;

        public Relation DifferentTeams => _differentTeams;

        public Relation SameTeam => _sameTeam;

        public Relation Unaffiliated => _unaffiliated;

        public int RowCount => _rows.Count;

        public void AddRow(TeamRelationRow row, string from = null) {
            if (row == null || row.A == null || row.B == null) {
                _problems.Add((from ?? "A rules asset") + " has a row with no team.");
                return;
            }
            var key = new Pair(row.A, row.B);
            TeamRelationRow existing;
            if (_rows.TryGetValue(key, out existing)) {
                if (existing.Relation != row.Relation || existing.Damage != row.Damage) {
                    _problems.Add((from ?? "A rules asset") + " gives " + row.A.Name + " and " + row.B.Name + " " + row.Relation + "/" + row.Damage + ", but " + existing.Relation + "/" + existing.Damage + " is already set; the first stays.");
                }
                return;
            }
            _rows[key] = row;
        }

        /// <summary>How <paramref name="a"/> stands toward <paramref name="b"/> by the matrix. A team is <c>null</c> for an entity on none.</summary>
        public Relation Get(TeamDefinition a, TeamDefinition b) {
            if (a == null || b == null) return _unaffiliated;
            TeamRelationRow row;
            if (_rows.TryGetValue(new Pair(a, b), out row)) return row.Relation;
            return a == b ? _sameTeam : _differentTeams;
        }

        /// <summary>What the pair's row says about hits between the two (<see cref="PairPermission.Inherit"/> with no row).</summary>
        public PairPermission PermissionFor(TeamDefinition a, TeamDefinition b) {
            if (a == null || b == null) return PairPermission.Inherit;
            TeamRelationRow row;
            return _rows.TryGetValue(new Pair(a, b), out row) ? row.Damage : PairPermission.Inherit;
        }
    }
}
