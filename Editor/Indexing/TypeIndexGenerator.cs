using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;

namespace BBUnity.Editor.Indexing {
    /// <summary>The types one assembly contributes to one extension point.</summary>
    public class TypeIndexEntry {
        public Type ExtensionPoint;
        public List<Type> Implementations = new List<Type>();
    }

    /// <summary>What <see cref="TypeIndexGenerator.Collect"/> found.</summary>
    public class TypeIndexReport {
        /// <summary>Entries by the name of the assembly that holds the implementations, ordered by extension point name.</summary>
        public readonly SortedDictionary<string, List<TypeIndexEntry>> ByAssembly =
            new SortedDictionary<string, List<TypeIndexEntry>>(StringComparer.Ordinal);

        /// <summary>Every <c>[ExtensionPoint]</c> type found, ordered by name.</summary>
        public readonly List<Type> ExtensionPoints = new List<Type>();

        /// <summary>Types that implement an extension point but cannot go in the index. Each is a build error.</summary>
        public readonly List<string> Problems = new List<string>();
    }

    /// <summary>
    /// Finds the implementations of every <see cref="ExtensionPointAttribute"/> type (with the editor's
    /// <c>TypeCache</c>) and writes them as the source of one generated registration class per assembly.
    /// </summary>
    public static class TypeIndexGenerator {

        public const string GeneratedFileName = "TypeIndex.g.cs";

        /// <summary>
        /// Collects the implementations that live in assemblies accepted by <paramref name="includeAssembly"/>.
        /// A type is indexed when it is concrete, not generic, and can be named from its own assembly.
        /// </summary>
        public static TypeIndexReport Collect(Func<Assembly, bool> includeAssembly) {
            var report = new TypeIndexReport();

            List<Type> extensionPoints = TypeCache.GetTypesWithAttribute<ExtensionPointAttribute>()
                .OrderBy(t => t.FullName, StringComparer.Ordinal).ToList();

            foreach (Type extensionPoint in extensionPoints) {
                report.ExtensionPoints.Add(extensionPoint);
                if (extensionPoint.IsGenericTypeDefinition) {
                    report.Problems.Add(extensionPoint + " is generic; an extension point cannot be.");
                    continue;
                }

                bool needsConstructor = ((ExtensionPointAttribute)Attribute.GetCustomAttribute(
                    extensionPoint, typeof(ExtensionPointAttribute), false)).RequiresDefaultConstructor;

                foreach (Type type in TypeCache.GetTypesDerivedFrom(extensionPoint).OrderBy(t => t.FullName, StringComparer.Ordinal)) {
                    if (type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition) continue;
                    if (type.IsNestedPrivate || type.IsNestedFamily || type.IsNestedFamANDAssem) continue;
                    if (!includeAssembly(type.Assembly)) continue;

                    if (!extensionPoint.IsVisible && extensionPoint.Assembly != type.Assembly) {
                        report.Problems.Add(type + " implements the internal extension point " + extensionPoint + " from another assembly.");
                        continue;
                    }
                    if (needsConstructor && !type.IsValueType && !HasDefaultConstructor(type)) {
                        report.Problems.Add(type + " implements " + extensionPoint + " but has no parameterless constructor.");
                        continue;
                    }

                    string assemblyName = type.Assembly.GetName().Name;
                    List<TypeIndexEntry> entries;
                    if (!report.ByAssembly.TryGetValue(assemblyName, out entries)) {
                        entries = new List<TypeIndexEntry>();
                        report.ByAssembly[assemblyName] = entries;
                    }
                    TypeIndexEntry entry = entries.FirstOrDefault(e => e.ExtensionPoint == extensionPoint);
                    if (entry == null) {
                        entry = new TypeIndexEntry { ExtensionPoint = extensionPoint };
                        entries.Add(entry);
                    }
                    entry.Implementations.Add(type);
                }
            }
            return report;
        }

        private static bool HasDefaultConstructor(Type type) {
            return type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null) != null;
        }

        /// <summary>The source of the registration class for one assembly. The same input always gives the same text.</summary>
        public static string GenerateSource(string assemblyName, IReadOnlyList<TypeIndexEntry> entries) {
            string className = "TypeIndexRegistration_" + Sanitize(assemblyName);
            var text = new StringBuilder();
            text.Append("// <auto-generated>\n");
            text.Append("//     Written by BBUnity (BBUnity > Indexing > Regenerate Type Index). Do not edit: it is rewritten\n");
            text.Append("//     when scripts reload, and the build fails if it is out of date.\n");
            text.Append("// </auto-generated>\n");
            text.Append("using UnityEngine;\n\n");
            text.Append("namespace BBUnity.Generated {\n");
            text.Append("    internal sealed class ").Append(className).Append(" : global::BBUnity.ITypeIndexRegistration {\n\n");
            text.Append("        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]\n");
            text.Append("        private static void RegisterOnLoad() {\n");
            text.Append("            new ").Append(className).Append("().Register();\n");
            text.Append("        }\n\n");
            text.Append("        public void Register() {\n");
            foreach (TypeIndexEntry entry in entries.OrderBy(e => e.ExtensionPoint.FullName, StringComparer.Ordinal)) {
                text.Append("            global::BBUnity.TypeIndex.Register(typeof(").Append(TypeName(entry.ExtensionPoint)).Append(")");
                foreach (Type type in entry.Implementations.OrderBy(t => t.FullName, StringComparer.Ordinal)) {
                    text.Append(",\n                typeof(").Append(TypeName(type)).Append(")");
                }
                text.Append(");\n");
            }
            text.Append("        }\n");
            text.Append("    }\n");
            text.Append("}\n");
            return text.ToString();
        }

        private static string TypeName(Type type) {
            return "global::" + type.FullName.Replace('+', '.');
        }

        private static string Sanitize(string assemblyName) {
            var result = new StringBuilder(assemblyName.Length);
            foreach (char c in assemblyName) result.Append(char.IsLetterOrDigit(c) ? c : '_');
            return result.ToString();
        }
    }
}
