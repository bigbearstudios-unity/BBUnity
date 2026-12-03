using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BBUnity.Diagnostics.Console {

    /// <summary>What the console shows: which levels and channels, and a search. It never removes a line from the buffer.</summary>
    public sealed class ConsoleFilter {

        private string _search = string.Empty;
        private bool _useRegex;
        private Regex _regex;
        private bool _regexInvalid;

        public bool ShowInfo = true;
        public bool ShowWarnings = true;
        public bool ShowErrors = true;

        /// <summary>Channels the user switched off; an empty set shows every channel.</summary>
        public readonly HashSet<string> HiddenChannels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Text (or a regular expression) that a line's message or channel must contain. Empty shows everything.</summary>
        public string Search {
            get { return _search; }
            set { _search = value ?? string.Empty; _regex = null; _regexInvalid = false; }
        }

        public bool UseRegex {
            get { return _useRegex; }
            set { _useRegex = value; _regex = null; _regexInvalid = false; }
        }

        /// <summary>True when <see cref="UseRegex"/> is on and the search is not a valid expression; the search then matches nothing out.</summary>
        public bool SearchIsInvalid {
            get { Prepare(); return _regexInvalid; }
        }

        public bool Passes(ConsoleEntry entry) {
            if (entry == null) return false;
            if (!PassesLevel(entry.Level)) return false;
            if (HiddenChannels.Contains(entry.Channel)) return false;
            return PassesSearch(entry);
        }

        private bool PassesLevel(LogLevel level) {
            if (level >= LogLevel.Error && level != LogLevel.None) return ShowErrors;
            if (level == LogLevel.Warning) return ShowWarnings;
            return ShowInfo;
        }

        private bool PassesSearch(ConsoleEntry entry) {
            if (_search.Length == 0) return true;
            if (!_useRegex) {
                return entry.Message.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0
                    || entry.Channel.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            Prepare();
            if (_regexInvalid) return true;
            return _regex.IsMatch(entry.Message) || _regex.IsMatch(entry.Channel);
        }

        private void Prepare() {
            if (!_useRegex || _regex != null || _regexInvalid || _search.Length == 0) return;
            try {
                _regex = new Regex(_search, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }
            catch (ArgumentException) {
                _regexInvalid = true;
            }
        }
    }
}
