using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BBUnity.Editor.Statistics {

    /// <summary>
    /// Writes the C# source of the generated statistics class: one property per statistic definition and, in a nested
    /// <c>Tags</c> class, one per tag those statistics use, each resolving through <c>Game.Definitions</c> by id. It is pure text
    /// work (no assets), so the output is the same for the same input and a test can check it.
    /// </summary>
    public static class StatisticsClassWriter {

        /// <summary>One property of the generated class.</summary>
        public readonly struct Member {

            public Member(string name, string typeName, string saveId) {
                Name = name;
                TypeName = typeName;
                SaveId = saveId;
            }

            /// <summary>The asset's name, before it is made into an identifier.</summary>
            public string Name { get; }

            /// <summary>The definition's type, as written in code (<c>ResourceStatisticDefinition</c>).</summary>
            public string TypeName { get; }

            /// <summary>The definition's id as it is saved, which the property looks it up by.</summary>
            public string SaveId { get; }
        }

        /// <summary>A name inside the class that a statistic or tag may not take.</summary>
        private static readonly HashSet<string> Reserved = new HashSet<string> { "Tags", "Find" };

        private static readonly HashSet<string> Keywords = new HashSet<string> {
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue",
            "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally",
            "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
            "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected",
            "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
            "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
            "using", "virtual", "void", "volatile", "while",
        };

        /// <summary>True if the text is a C# identifier that is not a keyword.</summary>
        public static bool IsValidIdentifier(string text) {
            if (string.IsNullOrEmpty(text) || Keywords.Contains(text)) return false;
            if (!IsStart(text[0])) return false;
            for (var i = 1; i < text.Length; i++) {
                if (!IsPart(text[i])) return false;
            }
            return true;
        }

        /// <summary>The problems with a class name and namespace (empty when both are fine). An empty namespace is allowed.</summary>
        public static List<string> ValidateNames(string className, string classNamespace) {
            var problems = new List<string>();
            if (!IsValidIdentifier(className)) {
                problems.Add("'" + className + "' is not a valid class name (letters, digits and underscores, not starting with a digit, and not a C# keyword).");
            }
            if (!string.IsNullOrEmpty(classNamespace)) {
                foreach (var segment in classNamespace.Split('.')) {
                    if (!IsValidIdentifier(segment)) {
                        problems.Add("'" + classNamespace + "' is not a valid namespace ('" + segment + "' is not an identifier).");
                        break;
                    }
                }
            }
            return problems;
        }

        /// <summary>
        /// Turns an asset name into a property name: words are joined in Pascal case ("Off balance" is <c>OffBalance</c>), anything
        /// else is dropped, and a leading digit or a keyword gets a safe form. Never returns an empty text.
        /// </summary>
        public static string ToIdentifier(string name) {
            var builder = new StringBuilder();
            var upperNext = true;
            foreach (var character in name ?? string.Empty) {
                if (!IsPart(character)) { upperNext = true; continue; }
                builder.Append(upperNext ? char.ToUpperInvariant(character) : character);
                upperNext = false;
            }
            if (builder.Length == 0) return "Unnamed";
            if (!IsStart(builder[0])) builder.Insert(0, '_');
            var result = builder.ToString();
            return Keywords.Contains(result) ? "@" + result : result;
        }

        /// <summary>The source of the class. Members are sorted by name so the file only changes when the content does.</summary>
        /// <param name="classNamespace">The namespace to put the class in, or empty for none.</param>
        public static string Write(string className, string classNamespace, IReadOnlyList<Member> statistics, IReadOnlyList<Member> tags) {
            var builder = new StringBuilder();
            var indent = string.IsNullOrEmpty(classNamespace) ? string.Empty : "    ";

            builder.Append("// <auto-generated>\n");
            builder.Append("// Written by BBUnity > Statistics > Generate Statistics Class. Do not edit: run it again after statistics change.\n");
            builder.Append("// </auto-generated>\n");
            builder.Append("using BBUnity;\n");
            builder.Append("using BBUnity.Identity;\n");
            builder.Append("using BBUnity.Statistics;\n");
            builder.Append("using BBUnity.Tags;\n\n");

            if (!string.IsNullOrEmpty(classNamespace)) builder.Append("namespace ").Append(classNamespace).Append(" {\n\n");

            builder.Append(indent).Append("/// <summary>The project's statistics (and the tags they use), found by id in the game's definitions. Needs a running game with the definition registry loaded.</summary>\n");
            builder.Append(indent).Append("[System.CodeDom.Compiler.GeneratedCode(\"BBUnity\", \"1\")]\n");
            builder.Append(indent).Append("public static class ").Append(className).Append(" {\n\n");

            var used = new HashSet<string>(Reserved) { className };
            AppendMembers(builder, indent + "    ", statistics, used);

            builder.Append(indent).Append("    /// <summary>The tags the statistics grant or react to.</summary>\n");
            builder.Append(indent).Append("    public static class Tags {\n\n");
            AppendMembers(builder, indent + "        ", tags, new HashSet<string> { "Tags" });
            builder.Append(indent).Append("    }\n\n");

            builder.Append(indent).Append("    private static T Find<T>(string id) where T : class, IIdentified {\n");
            builder.Append(indent).Append("        return Game.Definitions.Find<T>(UniqueId.Parse(id));\n");
            builder.Append(indent).Append("    }\n");
            builder.Append(indent).Append("}\n");

            if (!string.IsNullOrEmpty(classNamespace)) builder.Append("}\n");
            return builder.ToString();
        }

        private static void AppendMembers(StringBuilder builder, string indent, IReadOnlyList<Member> members, HashSet<string> used) {
            var sorted = new List<Member>(members);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));

            foreach (var member in sorted) {
                var name = ToIdentifier(member.Name);
                // A name the class already uses, or that two assets share, gets a number rather than breaking the class.
                var unique = name;
                for (var number = 2; used.Contains(unique); number++) unique = name + number.ToString(CultureInfo.InvariantCulture);
                used.Add(unique);

                builder.Append(indent).Append("public static ").Append(member.TypeName).Append(' ').Append(unique)
                    .Append(" => Find<").Append(member.TypeName).Append(">(\"").Append(Escape(member.SaveId)).Append("\");\n\n");
            }
        }

        private static string Escape(string text) {
            return (text ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        private static bool IsStart(char character) { return char.IsLetter(character) || character == '_'; }

        private static bool IsPart(char character) { return char.IsLetterOrDigit(character) || character == '_'; }
    }
}
