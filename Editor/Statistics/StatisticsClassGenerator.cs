using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

using BBUnity.Statistics;
using BBUnity.Tags;

namespace BBUnity.Editor.Statistics {

    /// <summary>
    /// Writes the game's statistics class (<c>Statistics.Health</c>) from the statistic definitions in the project. The class
    /// name, namespace and file come from <see cref="StatisticsClassSettings"/>, and a name that would clash with a type or
    /// namespace is refused with the reason, so a project that already has a <c>Statistics</c> class picks another.
    /// </summary>
    public static class StatisticsClassGenerator {

        public const string SettingsPath = "Assets/BBUnity/StatisticsClassSettings.asset";

        /// <summary>What a generation found, and whether it wrote the file.</summary>
        public sealed class Result {
            public readonly List<string> Errors = new List<string>();
            public readonly List<string> Warnings = new List<string>();
            public string Source;
            public bool Written;
            public bool Succeeded => Errors.Count == 0;
        }

        [MenuItem("BBUnity/In Development/Statistics/Statistics Class Settings")]
        private static void SelectSettings() {
            var settings = LoadOrCreateSettings();
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
        }

        [MenuItem("BBUnity/In Development/Statistics/Generate Statistics Class")]
        private static void GenerateFromMenu() {
            GenerateAndReport();
        }

        /// <summary>Generates the class and logs what happened (the menu, and the installer that makes the statistics).</summary>
        public static Result GenerateAndReport() {
            var settings = LoadOrCreateSettings();
            var result = Generate(settings);
            foreach (var warning in result.Warnings) Debug.LogWarning("Statistics class: " + warning, settings);
            foreach (var error in result.Errors) Debug.LogError("Statistics class: " + error, settings);
            if (result.Succeeded) {
                Debug.Log(result.Written
                    ? "Wrote " + settings.OutputPath + "."
                    : settings.OutputPath + " is already up to date.");
            }
            return result;
        }

        // A project that chose to have the class (its settings asset exists) and then lost the file (deleted, a bad merge) gets it
        // back when the editor loads, so the code that uses it compiles again. A project that never generated one is left alone.
        [InitializeOnLoadMethod]
        private static void RestoreMissingClass() {
            EditorApplication.delayCall += () => {
                var settings = AssetDatabase.LoadAssetAtPath<StatisticsClassSettings>(SettingsPath);
                if (settings == null || File.Exists(settings.OutputPath)) return;
                GenerateAndReport();
            };
        }

        public static StatisticsClassSettings LoadOrCreateSettings() {
            var settings = AssetDatabase.LoadAssetAtPath<StatisticsClassSettings>(SettingsPath);
            if (settings != null) return settings;

            var folder = Path.GetDirectoryName(SettingsPath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "BBUnity");
            settings = ScriptableObject.CreateInstance<StatisticsClassSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            return settings;
        }

        /// <summary>
        /// Checks the names and, if they are fine, writes the file (only when its text changed, so a regeneration that changes
        /// nothing does not recompile).
        /// </summary>
        public static Result Generate(StatisticsClassSettings settings) {
            var result = new Result();
            Check(settings, result);
            if (!result.Succeeded) return result;

            result.Source = Compose(settings);
            var path = settings.OutputPath;
            var existing = File.Exists(path) ? File.ReadAllText(path) : null;
            if (existing == result.Source) return result;

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, result.Source);
            AssetDatabase.ImportAsset(path);
            result.Written = true;
            return result;
        }

        /// <summary>True if the file on disk is what a generation would write now (a test that the class has not gone stale).</summary>
        public static bool IsUpToDate(StatisticsClassSettings settings) {
            var path = settings.OutputPath;
            return File.Exists(path) && File.ReadAllText(path) == Compose(settings);
        }

        /// <summary>The source a generation would write, from the statistic definitions in the project.</summary>
        public static string Compose(StatisticsClassSettings settings) {
            var statistics = new List<StatisticsClassWriter.Member>();
            var tags = new Dictionary<TagDefinition, StatisticsClassWriter.Member>();

            foreach (var definition in FindAll<StatisticDefinition>()) {
                var type = definition is ResourceStatisticDefinition ? nameof(ResourceStatisticDefinition) : nameof(ValueStatisticDefinition);
                if (!definition.Id.IsValid) continue;
                statistics.Add(new StatisticsClassWriter.Member(definition.name, type, definition.Id.ToSaveString()));
                foreach (var tag in TagsUsedBy(definition)) {
                    if (tag != null && tag.Id.IsValid && !tags.ContainsKey(tag)) {
                        tags[tag] = new StatisticsClassWriter.Member(tag.name, nameof(TagDefinition), tag.Id.ToSaveString());
                    }
                }
            }

            return StatisticsClassWriter.Write(settings.ClassName, settings.Namespace, statistics, tags.Values.ToList());
        }

        /// <summary>The tags a statistic's traits name: the ones its thresholds grant and the ones it ignores damage while held.</summary>
        public static IEnumerable<TagDefinition> TagsUsedBy(StatisticDefinition definition) {
            var thresholds = definition.Get<StatisticThresholds>();
            if (thresholds != null) {
                foreach (var threshold in thresholds.Items) {
                    if (threshold == null) continue;
                    foreach (var reaction in threshold.Reactions) {
                        var grant = reaction as StatisticThresholdGrantTag;
                        if (grant != null) yield return grant.Tag;
                    }
                }
            }

            var ignores = definition.Get<IgnoresDamageWhile>();
            if (ignores != null) {
                foreach (var tag in ignores.While.All.Tags) yield return tag;
                foreach (var tag in ignores.While.Any.Tags) yield return tag;
                foreach (var tag in ignores.While.None.Tags) yield return tag;
            }
        }

        // ---- the name checks ----

        private static void Check(StatisticsClassSettings settings, Result result) {
            result.Errors.AddRange(StatisticsClassWriter.ValidateNames(settings.ClassName, settings.Namespace));
            if (string.IsNullOrEmpty(settings.OutputPath) || !settings.OutputPath.StartsWith("Assets/", StringComparison.Ordinal) || !settings.OutputPath.EndsWith(".cs", StringComparison.Ordinal)) {
                result.Errors.Add("The output path must be a .cs file under Assets.");
            }
            if (!result.Succeeded) return;

            CheckClashes(settings.ClassName, settings.Namespace, AppDomain.CurrentDomain.GetAssemblies(), result);
        }

        /// <summary>
        /// Looks for what the name would clash with in the loaded assemblies: a type of the same full name (an error, unless it is
        /// the class an earlier generation wrote), a namespace of that name (an error), and the same simple name elsewhere or as
        /// a member of a game class (warnings, because they only matter where both are in scope).
        /// </summary>
        public static void CheckClashes(string className, string classNamespace, IEnumerable<Assembly> assemblies, Result result) {
            var fullName = string.IsNullOrEmpty(classNamespace) ? className : classNamespace + "." + className;
            var otherTypes = new List<string>();
            var shadowing = new List<string>();
            var namespaceReported = false;

            foreach (var assembly in assemblies) {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException exception) { types = exception.Types.Where(type => type != null).ToArray(); }

                var game = IsGameAssembly(assembly);
                foreach (var type in types) {
                    if (type.IsNested) continue;

                    if (type.FullName == fullName && !IsGenerated(type)) {
                        result.Errors.Add("A type named '" + fullName + "' already exists (in " + assembly.GetName().Name + "). Choose another class name or namespace.");
                    }
                    if (!namespaceReported && (type.Namespace == fullName || (type.Namespace != null && type.Namespace.StartsWith(fullName + ".", StringComparison.Ordinal)))) {
                        namespaceReported = true;
                        result.Errors.Add("'" + fullName + "' is a namespace (of " + type.FullName + "), so a class cannot take that name. Choose another class name or namespace.");
                    }
                    if (type.Name == className && type.FullName != fullName && !IsGenerated(type)) otherTypes.Add(type.FullName);

                    if (game && typeof(Component).IsAssignableFrom(type) && HasMember(type, className)) shadowing.Add(type.FullName);
                }
            }

            if (otherTypes.Count > 0) {
                result.Warnings.Add("Other types are also called '" + className + "' (" + Preview(otherTypes) + "). Code that uses both namespaces will need to say which one.");
            }
            if (shadowing.Count > 0) {
                result.Warnings.Add("These classes have a member called '" + className + "', which hides the generated class inside them (" + Preview(shadowing) + "). Write the full name there, or choose another class name.");
            }
            if (string.IsNullOrEmpty(classNamespace) && className == "BBUnity") {
                result.Errors.Add("'BBUnity' is the framework's namespace.");
            }
        }

        private static bool IsGenerated(Type type) {
            return type.GetCustomAttributes(typeof(GeneratedCodeAttribute), false).OfType<GeneratedCodeAttribute>().Any(a => a.Tool == "BBUnity");
        }

        private static bool IsGameAssembly(Assembly assembly) {
            var name = assembly.GetName().Name;
            return !(name.StartsWith("Unity", StringComparison.Ordinal) || name.StartsWith("System", StringComparison.Ordinal) || name.StartsWith("mscorlib", StringComparison.Ordinal)
                || name.StartsWith("Mono", StringComparison.Ordinal) || name.StartsWith("netstandard", StringComparison.Ordinal) || name.StartsWith("nunit", StringComparison.Ordinal)
                || name.StartsWith("Microsoft", StringComparison.Ordinal));
        }

        private static bool HasMember(Type type, string name) {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            return type.GetMember(name, flags).Length > 0;
        }

        private static string Preview(List<string> names) {
            names.Sort(StringComparer.Ordinal);
            return string.Join(", ", names.Take(3)) + (names.Count > 3 ? " and " + (names.Count - 3) + " more" : string.Empty);
        }

        private static List<T> FindAll<T>() where T : ScriptableObject {
            var found = new List<T>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + typeof(T).Name)) {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) found.Add(asset);
            }
            return found;
        }
    }
}
