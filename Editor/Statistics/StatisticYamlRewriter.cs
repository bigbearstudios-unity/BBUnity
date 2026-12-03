using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace BBUnity.Editor.Statistics {

    /// <summary>
    /// Rewrites the old statistic type references in Unity's saved text (scenes, prefabs, assets) into definition references.
    /// The old classes carried a statistic as <c>_statisticTypeName: ...Specialized.HealthValue, Unity.BBUnity, ...</c>; the new ones
    /// point at the statistic's definition asset. The old fields no longer exist on the classes, so Unity cannot read them through
    /// a serialized object, which is why the migration works on the text. It is pure (text in, text out), so it is tested on
    /// copies of real saved data. It leaves everything it does not understand untouched and says so in <see cref="Result.Problems"/>.
    /// </summary>
    public static class StatisticYamlRewriter {

        public sealed class Result {
            public string Text;
            public readonly List<string> Changes = new List<string>();
            public readonly List<string> Problems = new List<string>();
            public bool Changed => Changes.Count > 0;
        }

        // The classes that held a statistic reference, by the new field they now hold a definition in.
        private static readonly HashSet<string> DefinitionOwners = new HashSet<string> {
            "FlatReduction", "PercentageReduction", "StatisticMagnitude", "StatisticPercentageMagnitude",
            "StatisticDamageValue", "StatisticPercentageDamageValue",
        };

        private static readonly Regex KeyLine = new Regex(@"^(?<lead> *(?:- )?)(?<key>_targetStatistic|_targetAttribute|_statistic|_attribute):\s*$", RegexOptions.Compiled);
        private static readonly Regex TypeLine = new Regex(@"^(?<child> +)_statisticTypeName:(?<rest>.*)$", RegexOptions.Compiled);
        private static readonly Regex ManagedClass = new Regex(@"type: \{class: (?<name>\w+),", RegexOptions.Compiled);
        private static readonly Regex ScriptClass = new Regex(@"m_EditorClassIdentifier: .*?(?<name>\w+)\s*$", RegexOptions.Compiled);

        /// <param name="findGuid">Gives the guid of the definition asset for a statistic's name (<c>Health</c>), or null when there is none.</param>
        public static Result Rewrite(string yaml, Func<string, string> findGuid) {
            var result = new Result();
            if (string.IsNullOrEmpty(yaml)) {
                result.Text = yaml ?? string.Empty;
                return result;
            }

            var lines = yaml.Split('\n');
            var output = new StringBuilder(yaml.Length);
            string owner = null;

            for (var i = 0; i < lines.Length; i++) {
                var line = lines[i];
                var terminator = i < lines.Length - 1 ? "\n" : string.Empty;
                var text = line.TrimEnd('\r');
                var carriage = line.Length > text.Length ? "\r" : string.Empty;

                if (text.StartsWith("--- ", StringComparison.Ordinal)) owner = null;
                var managed = ManagedClass.Match(text);
                if (managed.Success) owner = managed.Groups["name"].Value;
                else if (text.TrimStart().StartsWith("m_EditorClassIdentifier:", StringComparison.Ordinal)) {
                    var script = ScriptClass.Match(text);
                    owner = script.Success ? script.Groups["name"].Value : null;
                }

                var key = KeyLine.Match(text);
                if (key.Success && i + 1 < lines.Length) {
                    var lead = key.Groups["lead"].Value;
                    var next = TypeLine.Match(lines[i + 1].TrimEnd('\r'));
                    if (next.Success && next.Groups["child"].Value.Length == lead.Length + 2) {
                        var end = i + 1;
                        var typeText = next.Groups["rest"].Value.Trim();
                        while (end + 1 < lines.Length && IndentOf(lines[end + 1]) > next.Groups["child"].Value.Length) {
                            end++;
                            typeText += " " + lines[end].Trim();
                        }

                        var replacement = Replace(lead, key.Groups["key"].Value, typeText, owner, findGuid, i + 1, result);
                        if (replacement != null) {
                            output.Append(replacement).Append(carriage).Append(end < lines.Length - 1 ? "\n" : string.Empty);
                            i = end;
                            continue;
                        }
                    }
                }

                output.Append(line).Append(terminator);
            }

            result.Text = output.ToString();
            return result;
        }

        private static string Replace(string lead, string oldKey, string typeText, string owner, Func<string, string> findGuid, int lineNumber, Result result) {
            var comma = typeText.IndexOf(',');
            var fullName = (comma < 0 ? typeText : typeText.Substring(0, comma)).Trim();
            var simple = fullName.Substring(fullName.LastIndexOf('.') + 1);
            var statistic = simple.EndsWith("Value", StringComparison.Ordinal) ? simple.Substring(0, simple.Length - "Value".Length) : simple;

            string newKey;
            if (oldKey == "_targetStatistic" || oldKey == "_targetAttribute") newKey = "_target";
            else if (owner == "StatisticBar") newKey = "_statistic";
            else if (owner != null && DefinitionOwners.Contains(owner)) newKey = "_definition";
            else {
                result.Problems.Add("line " + lineNumber + ": '" + oldKey + "' belongs to '" + (owner ?? "an unknown owner") + "', which the migration does not know; left as it was.");
                return null;
            }

            var guid = statistic.Length == 0 ? null : findGuid(statistic);
            if (string.IsNullOrEmpty(guid)) {
                result.Problems.Add("line " + lineNumber + ": no statistic definition named '" + statistic + "' (from " + fullName + "); left as it was.");
                return null;
            }

            result.Changes.Add("line " + lineNumber + ": " + oldKey + " (" + simple + ") -> " + newKey + " (" + statistic + " definition)");
            return lead + newKey + ": {fileID: 11400000, guid: " + guid + ", type: 2}";
        }

        private static int IndentOf(string line) {
            var text = line.TrimEnd('\r');
            if (text.Trim().Length == 0) return 0;
            var count = 0;
            while (count < text.Length && text[count] == ' ') count++;
            return count;
        }
    }
}
