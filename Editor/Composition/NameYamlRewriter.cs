using System.Collections.Generic;
using System.Text;

namespace BBUnity.Editor.Composition {

    /// <summary>
    /// 4.8: the text rewrite behind <see cref="NameMigration"/>. A definition used to keep its name only as the source text of
    /// <c>_nameText</c>; it now has a plain <c>_name</c> beside it. For each saved object that has a non-empty
    /// <c>_nameText._sourceText</c> and no <c>_name</c> yet, a <c>_name</c> line with the same text is added before
    /// <c>_nameText</c>. <c>_nameText</c> itself is left alone, because it holds the permanent text id the translations key on.
    /// Works on the saved text, so it needs no Unity; running it again changes nothing.
    /// </summary>
    public static class NameYamlRewriter {

        private const string NameTextLine = "  _nameText:";
        private const string SourceTextKey = "    _sourceText:";

        public sealed class Result {
            public string Text;
            public readonly List<string> Changes = new List<string>();
            public bool Changed { get { return Changes.Count > 0; } }
        }

        public static Result Rewrite(string yaml) {
            var result = new Result { Text = yaml };
            var newline = yaml.Contains("\r\n") ? "\r\n" : "\n";
            var lines = yaml.Replace("\r\n", "\n").Split('\n');

            var output = new List<string>(lines.Length + 4);
            var start = 0;
            for (var i = 0; i <= lines.Length; i++) {
                var endOfDocument = i == lines.Length || lines[i].StartsWith("--- ");
                if (!endOfDocument) continue;
                RewriteDocument(lines, start, i, output, result);
                start = i;
            }

            if (result.Changed) result.Text = string.Join(newline, output);
            return result;
        }

        private static void RewriteDocument(string[] lines, int start, int end, List<string> output, Result result) {
            var nameTextAt = -1;
            var hasName = false;
            for (var i = start; i < end; i++) {
                if (lines[i] == NameTextLine) nameTextAt = i;
                else if (lines[i].StartsWith("  _name:")) hasName = true;
            }

            string source = null;
            if (nameTextAt >= 0 && !hasName) {
                for (var i = nameTextAt + 1; i < end && lines[i].StartsWith("    "); i++) {
                    if (!lines[i].StartsWith(SourceTextKey)) continue;
                    var value = new StringBuilder(lines[i].Substring(SourceTextKey.Length).Trim());
                    // A long text is wrapped onto more indented lines.
                    for (var j = i + 1; j < end && lines[j].StartsWith("     "); j++) value.Append(' ').Append(lines[j].Trim());
                    source = value.ToString();
                    break;
                }
            }

            var rewrite = !string.IsNullOrEmpty(source);
            for (var i = start; i < end; i++) {
                if (rewrite && i == nameTextAt) output.Add("  _name: " + source);
                output.Add(lines[i]);
            }
            if (rewrite) result.Changes.Add("copied the name text '" + source + "' into _name");
        }
    }
}
