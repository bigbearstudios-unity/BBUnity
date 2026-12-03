using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Migrations {

    /// <summary>A type that has moved: where it used to be, as Unity writes it in a text asset, and where it is now.</summary>
    public sealed class MovedTypeEntry {

        public string OldNamespace;
        public string OldAssembly;
        public string OldName;
        public string NewNamespace;
        public string NewAssembly;
        public string NewName;

        /// <summary>One entry for each <see cref="BBUnityMovedFromAttribute"/> on the type.</summary>
        public static List<MovedTypeEntry> From(Type type) {
            var entries = new List<MovedTypeEntry>();
            foreach (BBUnityMovedFromAttribute moved in type.GetCustomAttributes(typeof(BBUnityMovedFromAttribute), false)) {
                var old = moved.Resolve(type);
                entries.Add(new MovedTypeEntry {
                    OldNamespace = old.Namespace, OldAssembly = old.Assembly, OldName = old.Name,
                    NewNamespace = type.Namespace ?? string.Empty, NewAssembly = type.Assembly.GetName().Name, NewName = BBUnityMovedFromAttribute.SerializedName(type),
                });
            }
            return entries;
        }

        /// <summary>Every moved type in the editor's loaded assemblies, ordered so the list is the same on every machine.</summary>
        public static List<MovedTypeEntry> CollectAll() {
            var entries = new List<MovedTypeEntry>();
            foreach (var type in TypeCache.GetTypesWithAttribute<BBUnityMovedFromAttribute>()) entries.AddRange(From(type));
            entries.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            return entries;
        }

        internal string Key => OldNamespace + "|" + OldAssembly + "|" + OldName;

        internal string OldText => Format(OldName, OldNamespace, OldAssembly);

        internal string NewText => Format(NewName, NewNamespace, NewAssembly);

        private static string Format(string name, string ns, string assembly) {
            return "{class: " + name + ", ns: " + ns + ", asm: " + assembly + "}";
        }
    }

    /// <summary>
    /// Rewrites the type names that Unity stores for <c>[SerializeReference]</c> data in text-serialized assets
    /// (<c>type: {class: Foo, ns: Bar, asm: Baz}</c>) from the old name to the current one.
    /// </summary>
    public static class MovedTypeRewriter {

        private static readonly Regex TypeReference = new Regex(@"\{class:\s+(?<c>[^,}]*),\s+ns:\s+(?<n>[^,}]*),\s+asm:\s+(?<a>[^,}]*)\}", RegexOptions.Compiled);

        /// <summary>Returns the text with every moved type name replaced. <paramref name="count"/> is how many names changed.</summary>
        public static string Rewrite(string text, IReadOnlyList<MovedTypeEntry> moves, out int count) {
            var table = new Dictionary<string, MovedTypeEntry>(StringComparer.Ordinal);
            foreach (var move in moves) table[move.Key] = move;

            var changed = 0;
            var result = TypeReference.Replace(text, match => {
                MovedTypeEntry move;
                if (!table.TryGetValue(match.Groups["n"].Value + "|" + match.Groups["a"].Value + "|" + match.Groups["c"].Value, out move)) return match.Value;
                changed++;
                return move.NewText;
            });
            count = changed;
            return result;
        }
    }

    /// <summary>
    /// Rewrites old type names in the project's text assets (<c>.asset</c>, <c>.prefab</c>, <c>.unity</c>) for every
    /// type marked <see cref="BBUnityMovedFromAttribute"/>. Its id contains a fingerprint of the move table, so each new
    /// set of moves is a new migration that runs once.
    /// </summary>
    public sealed class MovedTypeMigration : IMigration {

        internal const string IdPrefix = "bbunity.moved-types.";

        private static readonly string[] Extensions = { ".asset", ".prefab", ".unity" };

        private readonly IReadOnlyList<MovedTypeEntry> _moves;
        private readonly string[] _roots;

        public MovedTypeMigration() : this(MovedTypeEntry.CollectAll(), new[] { "Assets" }) { }

        public MovedTypeMigration(IReadOnlyList<MovedTypeEntry> moves, string[] roots) {
            _moves = moves;
            _roots = roots;
        }

        public string Id {
            get {
                var hash = StableHash.Empty;
                foreach (var move in _moves) hash = StableHash.Combine(hash, StableHash.Hash(move.OldText + "=>" + move.NewText));
                return IdPrefix + hash.ToString("x16");
            }
        }

        public string Description => "Rewrite the old names of " + _moves.Count + " moved type(s) in project assets.";

        public MigrationReport Run(bool dryRun) {
            var report = new MigrationReport(Id, dryRun);
            if (_moves.Count == 0) return report;

            var wroteAny = false;
            foreach (var root in _roots) {
                if (!Directory.Exists(root)) continue;
                foreach (var path in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)) {
                    if (Array.IndexOf(Extensions, Path.GetExtension(path)) < 0) continue;
                    var text = File.ReadAllText(path);
                    if (!text.StartsWith("%YAML", StringComparison.Ordinal)) continue;

                    int count;
                    var rewritten = MovedTypeRewriter.Rewrite(text, _moves, out count);
                    if (count == 0) continue;

                    report.Changes.Add(path.Replace('\\', '/') + ": " + count + " type name(s)");
                    if (dryRun) continue;
                    try {
                        File.WriteAllText(path, rewritten, new UTF8Encoding(false));
                        wroteAny = true;
                    } catch (Exception e) {
                        report.Errors.Add(path + ": " + e.Message);
                    }
                }
            }
            if (wroteAny) AssetDatabase.Refresh();
            return report;
        }
    }
}
