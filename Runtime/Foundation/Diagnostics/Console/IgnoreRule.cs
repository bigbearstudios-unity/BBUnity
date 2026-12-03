using System;
using System.Text.RegularExpressions;
using UnityEngine;

namespace BBUnity.Diagnostics.Console {

    /// <summary>What an <see cref="IgnoreRule"/> matches on.</summary>
    public enum IgnoreRuleKind {
        /// <summary>Every line on a channel.</summary>
        Channel,
        /// <summary>Lines on a channel at or below a level (ignore <c>AI</c> at <c>Info</c> and its <c>Trace</c> lines go too).</summary>
        ChannelAtLevel,
        /// <summary>Lines whose message contains some text, or matches a regular expression, optionally on one channel.</summary>
        Pattern,
    }

    /// <summary>
    /// A line the developer does not want to see in the console window. An ignored line is still in the
    /// <see cref="ConsoleBuffer"/> and can be shown again; Unity's own console is not affected.
    /// </summary>
    [Serializable]
    public sealed class IgnoreRule {

        [SerializeField] private bool _enabled = true;
        [SerializeField] private IgnoreRuleKind _kind;
        [SerializeField, Tooltip("The channel the rule is for. For a pattern rule, empty means any channel.")]
        private string _channel = string.Empty;
        [SerializeField, Tooltip("For 'Channel At Level': lines at this level and below are ignored.")]
        private LogLevel _level = LogLevel.Info;
        [SerializeField, Tooltip("For a pattern rule: the text a message contains, or the regular expression it matches.")]
        private string _pattern = string.Empty;
        [SerializeField, Tooltip("Treat the pattern as a regular expression.")]
        private bool _isRegex;
        [SerializeField, Tooltip("Why the rule exists. Shown only here.")]
        private string _note = string.Empty;

        [NonSerialized] private Regex _regex;
        [NonSerialized] private string _regexSource;
        [NonSerialized] private bool _regexInvalid;

        public IgnoreRule() { }

        public bool Enabled { get { return _enabled; } set { _enabled = value; } }
        public IgnoreRuleKind Kind { get { return _kind; } set { _kind = value; } }
        public string Channel { get { return _channel ?? string.Empty; } set { _channel = value; } }
        public LogLevel Level { get { return _level; } set { _level = value; } }
        public string Pattern { get { return _pattern ?? string.Empty; } set { _pattern = value; _regex = null; } }
        public bool IsRegex { get { return _isRegex; } set { _isRegex = value; _regex = null; } }
        public string Note { get { return _note ?? string.Empty; } set { _note = value; } }

        public static IgnoreRule ForChannel(string channel) {
            return new IgnoreRule { Kind = IgnoreRuleKind.Channel, Channel = channel };
        }

        public static IgnoreRule ForChannelAtLevel(string channel, LogLevel level) {
            return new IgnoreRule { Kind = IgnoreRuleKind.ChannelAtLevel, Channel = channel, Level = level };
        }

        public static IgnoreRule ForText(string text, string channel = "") {
            return new IgnoreRule { Kind = IgnoreRuleKind.Pattern, Pattern = text, Channel = channel };
        }

        /// <summary>True when the rule is on and the entry is one it hides.</summary>
        public bool Matches(ConsoleEntry entry) {
            if (!_enabled || entry == null) return false;
            switch (_kind) {
                case IgnoreRuleKind.Channel:
                    return SameChannel(entry);
                case IgnoreRuleKind.ChannelAtLevel:
                    return SameChannel(entry) && entry.Level <= _level;
                case IgnoreRuleKind.Pattern:
                    if (Channel.Length > 0 && !SameChannel(entry)) return false;
                    return MatchesPattern(entry.Message);
                default:
                    return false;
            }
        }

        private bool SameChannel(ConsoleEntry entry) {
            return string.Equals(entry.Channel, Channel, StringComparison.OrdinalIgnoreCase);
        }

        private bool MatchesPattern(string message) {
            var pattern = Pattern;
            if (pattern.Length == 0) return false;
            if (!_isRegex) return message.IndexOf(pattern, StringComparison.OrdinalIgnoreCase) >= 0;

            if (_regex == null || _regexSource != pattern) {
                _regexSource = pattern;
                _regexInvalid = false;
                try {
                    _regex = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                }
                catch (ArgumentException) {
                    _regex = null;
                    _regexInvalid = true;
                }
            }
            return !_regexInvalid && _regex != null && _regex.IsMatch(message);
        }

        /// <summary>A one-line description for the window and menus.</summary>
        public string Describe() {
            switch (_kind) {
                case IgnoreRuleKind.Channel:
                    return "channel " + Channel;
                case IgnoreRuleKind.ChannelAtLevel:
                    return "channel " + Channel + " at " + _level + " and below";
                default:
                    var where = Channel.Length > 0 ? " on " + Channel : string.Empty;
                    return (_isRegex ? "matching /" + Pattern + "/" : "containing \"" + Pattern + "\"") + where;
            }
        }
    }
}
