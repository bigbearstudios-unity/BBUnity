using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using CompilationAssembly = UnityEditor.Compilation.Assembly;
using UnityEngine;

namespace BBUnity.Editor.Indexing {
    /// <summary>
    /// Keeps the generated <c>TypeIndex.g.cs</c> files up to date: on script reload, from a menu command and before a
    /// build. It also registers the generated indexes in the editor, so <see cref="TypeIndex"/> works outside play mode.
    /// </summary>
    [InitializeOnLoad]
    public static class TypeIndexUpdater {

        private const string FoundationAssembly = "Unity.BBUnity.Foundation";

        /// <summary>One file the updater would write (<see cref="Text"/>) or delete (<see cref="Text"/> is null).</summary>
        public class Change {
            /// <summary>The asset path of the file (<c>Packages/com.bigbearstudios.bbunity/Runtime/TypeIndex.g.cs</c>), for the AssetDatabase.</summary>
            public string Path;

            /// <summary>The file's path on disk.</summary>
            public string FullPath;

            public string Text;
        }

        static TypeIndexUpdater() {
            RegisterGeneratedIndexes();
            EditorApplication.delayCall += () => {
                if (!EditorApplication.isPlayingOrWillChangePlaymode) Update();
            };
        }

        [MenuItem("BBUnity/In Development/Indexing/Regenerate Type Index")]
        private static void RegenerateFromMenu() {
            int changed = Update();
            Debug.Log(changed == 0 ? "Type index is up to date." : "Type index: " + changed + " file(s) rewritten.");
        }

        /// <summary>Runs every generated registration, so <see cref="TypeIndex"/> is filled in the editor.</summary>
        public static void RegisterGeneratedIndexes() {
            foreach (Type type in TypeCache.GetTypesDerivedFrom<ITypeIndexRegistration>()) {
                if (type.IsAbstract) continue;
                ((ITypeIndexRegistration)Activator.CreateInstance(type, true)).Register();
            }
        }

        /// <summary>Writes the files that are out of date and returns how many changed. Logs every problem as an error.</summary>
        public static int Update() {
            List<Change> changes = Plan(true);
            if (changes.Count == 0) return 0;

            string root = ProjectRoot;
            foreach (Change change in changes) {
                if (change.Text == null) {
                    AssetDatabase.DeleteAsset(change.Path);
                } else {
                    File.WriteAllText(change.FullPath, change.Text);
                }
            }
            AssetDatabase.Refresh();
            return changes.Count;
        }

        /// <summary>Collects the implementations in every assembly that goes into a player build (no editor or test assemblies).</summary>
        public static TypeIndexReport CollectForPlayer() {
            var included = new HashSet<string>(PlayerAssemblies().Select(a => a.name));
            return TypeIndexGenerator.Collect(a => included.Contains(a.GetName().Name));
        }

        private static CompilationAssembly[] PlayerAssemblies() {
            return CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies);
        }

        /// <summary>What <see cref="Update"/> would change. Empty when every generated file is current.</summary>
        public static List<Change> Plan(bool logProblems = false) {
            CompilationAssembly[] assemblies = PlayerAssemblies();
            TypeIndexReport report = CollectForPlayer();

            var problems = new List<string>(report.Problems);
            var changes = new List<Change>();
            string root = ProjectRoot;

            foreach (CompilationAssembly assembly in assemblies) {
                string asmdef = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(assembly.name);
                List<TypeIndexEntry> entries;
                bool hasEntries = report.ByAssembly.TryGetValue(assembly.name, out entries);

                string directory;
                if (asmdef == null || !TryResolveDirectory(asmdef, root, out directory)) {
                    if (hasEntries) problems.Add("Assembly " + assembly.name + " has extension point implementations but is not ours to write to.");
                    continue;
                }

                string path = (System.IO.Path.GetDirectoryName(asmdef) + "/" + TypeIndexGenerator.GeneratedFileName).Replace('\\', '/');
                string fullPath = System.IO.Path.Combine(directory, TypeIndexGenerator.GeneratedFileName);
                bool exists = File.Exists(fullPath);

                if (!hasEntries) {
                    if (exists) changes.Add(new Change { Path = path, FullPath = fullPath });
                    continue;
                }

                if (assembly.name != FoundationAssembly && !assembly.assemblyReferences.Any(r => r.name == FoundationAssembly)) {
                    problems.Add("Assembly " + assembly.name + " has extension point implementations but does not reference " + FoundationAssembly + ".");
                    continue;
                }

                string text = TypeIndexGenerator.GenerateSource(assembly.name, entries);
                if (!exists || File.ReadAllText(fullPath) != text) changes.Add(new Change { Path = path, FullPath = fullPath, Text = text });
            }

            if (logProblems) {
                foreach (string problem in problems) Debug.LogError("Type index: " + problem);
            }
            Problems = problems;
            return changes;
        }

        /// <summary>The problems found by the last <see cref="Plan"/>.</summary>
        public static List<string> Problems { get; private set; } = new List<string>();

        private const string PackageName = "com.bigbearstudios.bbunity";

        // Only our own assemblies get a generated file: the game's, and BBUnity's. Returns the folder on disk that holds
        // the assembly definition. An embedded package's asset path uses its package name, not its folder name.
        private static bool TryResolveDirectory(string asmdefAssetPath, string root, out string directory) {
            directory = null;
            string assetDirectory = System.IO.Path.GetDirectoryName(asmdefAssetPath).Replace('\\', '/');

            if (asmdefAssetPath.StartsWith("Assets/", StringComparison.Ordinal)) {
                directory = System.IO.Path.Combine(root, assetDirectory);
                return true;
            }

            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(asmdefAssetPath);
            if (package == null || package.name != PackageName || package.source != UnityEditor.PackageManager.PackageSource.Embedded) return false;

            string relative = assetDirectory.Substring(Math.Min(assetDirectory.Length, package.assetPath.Length)).TrimStart('/');
            directory = relative.Length == 0 ? package.resolvedPath : System.IO.Path.Combine(package.resolvedPath, relative);
            return true;
        }

        private static string ProjectRoot {
            get { return Directory.GetParent(Application.dataPath).FullName; }
        }
    }

    /// <summary>Fails a build when the generated type index is out of date, so a player never ships a stale one.</summary>
    public class TypeIndexBuildCheck : IPreprocessBuildWithReport {

        public int callbackOrder { get { return 0; } }

        public void OnPreprocessBuild(BuildReport report) {
            List<TypeIndexUpdater.Change> changes = TypeIndexUpdater.Plan(true);
            if (TypeIndexUpdater.Problems.Count > 0) {
                throw new BuildFailedException("The type index has problems (see the errors above).");
            }
            if (changes.Count > 0) {
                TypeIndexUpdater.Update();
                throw new BuildFailedException("The generated type index was out of date and has been rewritten. Build again.");
            }
        }
    }
}
