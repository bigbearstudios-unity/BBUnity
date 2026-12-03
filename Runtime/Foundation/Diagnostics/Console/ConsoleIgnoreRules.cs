using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Diagnostics.Console {

    /// <summary>
    /// The project's list of console lines to hide in the BBUnity Console window. It is a project asset (kept in git, so
    /// the whole team ignores the same noise); the window creates it at <c>Assets/BBUnity/ConsoleIgnoreRules.asset</c>
    /// the first time a rule is added.
    /// </summary>
    public sealed class ConsoleIgnoreRules : ScriptableObject {

        private static int _revision;

        [SerializeField] private List<IgnoreRule> _rules = new List<IgnoreRule>();

        public IReadOnlyList<IgnoreRule> Rules => _rules;

        /// <summary>Grows whenever any rules asset is edited, so a window can tell that it must filter again.</summary>
        public static int Revision => _revision;

        public void Add(IgnoreRule rule) {
            if (rule == null) return;
            _rules.Add(rule);
            _revision++;
        }

        public void Remove(IgnoreRule rule) {
            if (_rules.Remove(rule)) _revision++;
        }

        /// <summary>The first enabled rule that hides the entry, or null when none does.</summary>
        public IgnoreRule FindMatch(ConsoleEntry entry) {
            for (var i = 0; i < _rules.Count; i++) {
                var rule = _rules[i];
                if (rule != null && rule.Matches(entry)) return rule;
            }
            return null;
        }

        public bool IsIgnored(ConsoleEntry entry) {
            return FindMatch(entry) != null;
        }

        private void OnValidate() {
            _revision++;
        }
    }
}
