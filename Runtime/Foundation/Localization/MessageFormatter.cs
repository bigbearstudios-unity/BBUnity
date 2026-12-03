using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BBUnity.Localization {
    /// <summary>
    /// Formats messages written in a small ICU MessageFormat style (Localization.md):
    /// <code>
    /// Picked up {count} {item}
    /// {count, plural, =0 {nothing} one {# goblin fang} other {# goblin fangs}}
    /// {target, select, male {his} female {her} other {their}} weapon
    /// Heals {amount:number} health, {chance:percent} of the time
    /// </code>
    /// A placeholder is <c>{name}</c>, <c>{name:formatter}</c>, <c>{name, plural, ...}</c> or <c>{name, select, ...}</c>.
    /// Inside a plural branch, <c>#</c> is the number. Write a literal <c>{</c>, <c>}</c>, <c>#</c> or backslash with a
    /// backslash before it. A plural or select needs an <c>other</c> branch. A missing argument is shown as its own
    /// placeholder, and a malformed message is returned unchanged (<see cref="Validate"/> says what is wrong), so
    /// formatting never throws and never hides the problem from a translator. Not thread safe.
    /// </summary>
    public sealed class MessageFormatter {

        private readonly Dictionary<string, ITextFormatter> _formatters = new Dictionary<string, ITextFormatter>(StringComparer.Ordinal);
        private readonly StringBuilder _builder = new StringBuilder();

        public MessageFormatter(IPluralRules pluralRules = null, CultureInfo culture = null) {
            PluralRules = pluralRules ?? EnglishPluralRules.Instance;
            Culture = culture ?? CultureInfo.GetCultureInfo("en-GB");
            Register(new NumberTextFormatter());
            Register(new PercentTextFormatter());
        }

        public IPluralRules PluralRules { get; }

        public CultureInfo Culture { get; }

        /// <summary>Adds or replaces a named formatter for <c>{value:name}</c>.</summary>
        public void Register(ITextFormatter formatter) {
            if (formatter == null) throw new ArgumentNullException(nameof(formatter));
            _formatters[formatter.Name] = formatter;
        }

        /// <summary>Returns null if the message is well formed, or a description of the first problem.</summary>
        public string Validate(string message) {
            string error;
            Parse(message ?? string.Empty, out error);
            return error;
        }

        public string Format(string message, TextArguments arguments = default) {
            if (string.IsNullOrEmpty(message)) return string.Empty;
            string error;
            var nodes = Parse(message, out error);
            if (error != null) return message;
            _builder.Length = 0;
            Append(nodes, arguments, double.NaN);
            return _builder.ToString();
        }

        // ---- evaluation ----

        private void Append(List<Node> nodes, TextArguments arguments, double hash) {
            for (var i = 0; i < nodes.Count; i++) {
                var node = nodes[i];
                switch (node.Kind) {
                    case NodeKind.Text:
                        _builder.Append(node.Text);
                        break;
                    case NodeKind.Hash:
                        _builder.Append(double.IsNaN(hash) ? "#" : FormatNumber(hash));
                        break;
                    case NodeKind.Argument:
                        AppendArgument(node, arguments);
                        break;
                    default:
                        AppendBranch(node, arguments, hash);
                        break;
                }
            }
        }

        private void AppendArgument(Node node, TextArguments arguments) {
            TextArgument argument;
            if (!arguments.TryGet(node.Name, out argument)) {
                _builder.Append('{').Append(node.Name).Append('}');
                return;
            }
            ITextFormatter formatter;
            if (node.FormatName != null && _formatters.TryGetValue(node.FormatName, out formatter)) {
                _builder.Append(formatter.Format(argument, Culture));
            } else {
                _builder.Append(argument.IsNumber ? FormatNumber(argument.Number) : argument.Text);
            }
        }

        private void AppendBranch(Node node, TextArguments arguments, double hash) {
            TextArgument argument;
            var found = arguments.TryGet(node.Name, out argument);
            var isPlural = node.Kind == NodeKind.Plural;
            var number = hash;
            Branch chosen = null;

            if (isPlural) {
                if (found && argument.IsNumber) {
                    number = argument.Number;
                    chosen = FindExact(node, number) ?? Find(node, PluralRules.Select(number).ToString());
                }
            } else if (found) {
                var value = argument.IsNumber ? FormatNumber(argument.Number) : argument.Text;
                chosen = Find(node, value);
            }

            chosen = chosen ?? Find(node, "other");
            Append(chosen.Nodes, arguments, number);
        }

        private static Branch FindExact(Node node, double number) {
            for (var i = 0; i < node.Branches.Count; i++) {
                var selector = node.Branches[i].Selector;
                double value;
                if (selector.Length > 1 && selector[0] == '='
                    && double.TryParse(selector.Substring(1), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                    && value == number) return node.Branches[i];
            }
            return null;
        }

        private static Branch Find(Node node, string selector) {
            for (var i = 0; i < node.Branches.Count; i++) {
                if (string.Equals(node.Branches[i].Selector, selector, StringComparison.OrdinalIgnoreCase)) return node.Branches[i];
            }
            return null;
        }

        private string FormatNumber(double number) {
            return number.ToString("#,##0.###", Culture);
        }

        // ---- parsing ----

        private enum NodeKind { Text, Hash, Argument, Plural, Select }

        private sealed class Branch {
            public string Selector;
            public List<Node> Nodes;
        }

        private sealed class Node {
            public NodeKind Kind;
            public string Text;
            public string Name;
            public string FormatName;
            public List<Branch> Branches;
        }

        private sealed class ParseFailure : Exception {
            public ParseFailure(string message) : base(message) { }
        }

        private static List<Node> Parse(string message, out string error) {
            var position = 0;
            try {
                var nodes = ParseNodes(message, ref position, false, false);
                error = null;
                return nodes;
            } catch (ParseFailure failure) {
                error = failure.Message;
                return null;
            }
        }

        private static List<Node> ParseNodes(string s, ref int i, bool inBranch, bool inPlural) {
            var nodes = new List<Node>();
            var text = new StringBuilder();
            while (i < s.Length) {
                var c = s[i];
                if (c == '\\') {
                    if (i + 1 >= s.Length) throw new ParseFailure("A backslash at the end of the message escapes nothing.");
                    text.Append(s[i + 1]);
                    i += 2;
                } else if (c == '{') {
                    Flush(text, nodes);
                    i++;
                    nodes.Add(ParsePlaceholder(s, ref i, inPlural));
                } else if (c == '}') {
                    if (!inBranch) throw new ParseFailure("An unmatched '}' at position " + i + ".");
                    Flush(text, nodes);
                    i++;
                    return nodes;
                } else if (c == '#' && inPlural) {
                    Flush(text, nodes);
                    nodes.Add(new Node { Kind = NodeKind.Hash });
                    i++;
                } else {
                    text.Append(c);
                    i++;
                }
            }
            if (inBranch) throw new ParseFailure("A '{' is never closed.");
            Flush(text, nodes);
            return nodes;
        }

        private static void Flush(StringBuilder text, List<Node> nodes) {
            if (text.Length == 0) return;
            nodes.Add(new Node { Kind = NodeKind.Text, Text = text.ToString() });
            text.Length = 0;
        }

        private static Node ParsePlaceholder(string s, ref int i, bool inPlural) {
            var name = ReadUntil(s, ref i, ":,}").Trim();
            if (name.Length == 0) throw new ParseFailure("A placeholder has no name.");
            if (i >= s.Length) throw new ParseFailure("The placeholder '{" + name + "' is never closed.");

            var separator = s[i++];
            if (separator == '}') return new Node { Kind = NodeKind.Argument, Name = name };
            if (separator == ':') {
                var format = ReadUntil(s, ref i, "}").Trim();
                if (i >= s.Length) throw new ParseFailure("The placeholder '{" + name + "' is never closed.");
                i++;
                return new Node { Kind = NodeKind.Argument, Name = name, FormatName = format.Length == 0 ? null : format };
            }

            var keyword = ReadUntil(s, ref i, ",}").Trim();
            if (i >= s.Length || s[i] != ',') throw new ParseFailure("'" + keyword + "' needs branches, such as '{" + name + ", " + keyword + ", other {...}}'.");
            i++;
            NodeKind kind;
            if (keyword == "plural") kind = NodeKind.Plural;
            else if (keyword == "select") kind = NodeKind.Select;
            else throw new ParseFailure("Unknown placeholder type '" + keyword + "'; use plural or select.");

            var node = new Node { Kind = kind, Name = name, Branches = new List<Branch>() };
            while (true) {
                SkipWhitespace(s, ref i);
                if (i >= s.Length) throw new ParseFailure("The " + keyword + " for '" + name + "' is never closed.");
                if (s[i] == '}') { i++; break; }

                var selector = ReadSelector(s, ref i);
                if (selector.Length == 0) throw new ParseFailure("A branch of '" + name + "' has no selector.");
                SkipWhitespace(s, ref i);
                if (i >= s.Length || s[i] != '{') throw new ParseFailure("The branch '" + selector + "' of '" + name + "' needs '{...}'.");
                i++;
                node.Branches.Add(new Branch { Selector = selector, Nodes = ParseNodes(s, ref i, true, kind == NodeKind.Plural || inPlural) });
            }
            if (Find(node, "other") == null) throw new ParseFailure("The " + keyword + " for '" + name + "' has no 'other' branch.");
            return node;
        }

        private static string ReadUntil(string s, ref int i, string stops) {
            var start = i;
            while (i < s.Length && stops.IndexOf(s[i]) < 0) i++;
            return s.Substring(start, i - start);
        }

        private static string ReadSelector(string s, ref int i) {
            var start = i;
            while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '{' && s[i] != '}') i++;
            return s.Substring(start, i - start);
        }

        private static void SkipWhitespace(string s, ref int i) {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }
    }
}
