using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace BBUnity.Diagnostics.Console {

    /// <summary>One line of a stack trace as the console reads it.</summary>
    public readonly struct ParsedFrame {

        public ParsedFrame(string raw, string method, string path, int line) {
            Raw = raw;
            Method = method;
            Path = path;
            Line = line;
        }

        /// <summary>The line as Unity wrote it.</summary>
        public string Raw { get; }

        /// <summary>The method without its arguments, such as <c>BBUnity.Statistics.StatisticState:Get</c>.</summary>
        public string Method { get; }

        /// <summary>The source file as Unity reported it (<c>Assets/...</c> or <c>Packages/...</c>); empty when none was given.</summary>
        public string Path { get; }

        /// <summary>The line number, or 0 when none was given.</summary>
        public int Line { get; }

        public bool HasSource => Path.Length > 0 && Line > 0;

        /// <summary>True for engine, framework and logging-plumbing frames, which say nothing about the developer's code.</summary>
        public bool IsPlumbing {
            get {
                return Method.StartsWith("UnityEngine.", StringComparison.Ordinal)
                    || Method.StartsWith("UnityEditor.", StringComparison.Ordinal)
                    || Method.StartsWith("System.", StringComparison.Ordinal)
                    || Method.StartsWith("BBUnity.Diagnostics.", StringComparison.Ordinal)
                    || (Method.StartsWith("Unity.", StringComparison.Ordinal) && Path.Length == 0);
            }
        }

        /// <summary>A short form, such as <c>StatisticState.Get (StatisticState.cs:88)</c>.</summary>
        public string ToShortString() {
            var text = ShortMethod(Method);
            if (HasSource) text += " (" + System.IO.Path.GetFileName(Path) + ":" + Line + ")";
            return text;
        }

        private static string ShortMethod(string method) {
            var parts = method.Split(new[] { '.', ':' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length <= 2) return string.Join(".", parts);
            return parts[parts.Length - 2] + "." + parts[parts.Length - 1];
        }
    }

    /// <summary>Reads the two stack trace shapes Unity writes (<c>Class:Method (args) (at path:12)</c> and the exception form <c>at Class.Method () [0x0] in path:12</c>).</summary>
    public static class StackTraceParser {

        private static readonly Regex EditorStyle = new Regex(@"^(?<method>.+?)\s*\((?<args>[^()]*)\)\s*\(at (?<path>.+?):(?<line>\d+)\)\s*$", RegexOptions.Compiled);
        private static readonly Regex DotNetStyle = new Regex(@"^\s*at (?<method>.+?)\s*\((?<args>[^()]*)\)(\s*\[[^\]]*\])?(\s+in (?<path>.+?):(?<line>\d+))?\s*$", RegexOptions.Compiled);

        public static List<ParsedFrame> Parse(string stackTrace) {
            var frames = new List<ParsedFrame>();
            if (string.IsNullOrEmpty(stackTrace)) return frames;

            var lines = stackTrace.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < lines.Length; i++) {
                var text = lines[i].TrimEnd('\r').Trim();
                if (text.Length == 0) continue;
                frames.Add(ParseLine(text));
            }
            return frames;
        }

        public static ParsedFrame ParseLine(string text) {
            var match = EditorStyle.Match(text);
            if (!match.Success) match = DotNetStyle.Match(text);
            if (!match.Success) return new ParsedFrame(text, text, string.Empty, 0);

            var path = match.Groups["path"].Success ? match.Groups["path"].Value : string.Empty;
            var line = match.Groups["line"].Success ? int.Parse(match.Groups["line"].Value) : 0;
            return new ParsedFrame(text, match.Groups["method"].Value.Trim(), path, line);
        }

        /// <summary>The first frame with a source line that is not engine or logging plumbing: where a developer would look first.</summary>
        public static bool TryFindSource(string stackTrace, out ParsedFrame frame) {
            foreach (var candidate in Parse(stackTrace)) {
                if (candidate.HasSource && !candidate.IsPlumbing) {
                    frame = candidate;
                    return true;
                }
            }
            frame = default;
            return false;
        }
    }
}
