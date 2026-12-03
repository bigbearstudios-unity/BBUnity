using BBUnity.Diagnostics;
using BBUnity.Diagnostics.Console;
using UnityEditor;
using UnityEditor.Compilation;

namespace BBUnity.Editor.Diagnostics.Console {

    /// <summary>
    /// Starts the shared console buffer as soon as the editor loads, so lines logged while the window is closed are
    /// still there when it opens, and keeps the history across recompiles. It does nothing to what Unity's console shows.
    /// </summary>
    [InitializeOnLoad]
    public static class ConsoleCapture {

        private const string ClearOnPlayKey = "BBUnity.Console.ClearOnPlay";

        static ConsoleCapture() {
            var buffer = ConsoleBuffer.Shared;
            buffer.Install();
            buffer.Restore(ConsoleStore.Load(ConsoleStore.DefaultPath));

            // Compiler errors and warnings are not logs: Unity shows them in its console through another route, so they are taken
            // from the compilation events. They survive a failed compile (no reload happens then), which is when they matter.
            CompilationPipeline.compilationStarted += OnCompilationStarted;
            CompilationPipeline.assemblyCompilationFinished += OnAssemblyCompiled;

            AssemblyReloadEvents.beforeAssemblyReload += Save;
            EditorApplication.quitting += Save;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        /// <summary>Whether entering play mode empties the console, like Unity's own Clear on Play.</summary>
        public static bool ClearOnPlay {
            get { return EditorPrefs.GetBool(ClearOnPlayKey, true); }
            set { EditorPrefs.SetBool(ClearOnPlayKey, value); }
        }

        private static void OnCompilationStarted(object context) {
            ConsoleBuffer.Shared.RemoveCompilerMessages();
        }

        private static void OnAssemblyCompiled(string assemblyPath, CompilerMessage[] messages) {
            foreach (var message in messages) {
                var level = Level(message.type);
                if (level == null) continue;
                ConsoleBuffer.Shared.AddCompilerMessage(level.Value, message.message, message.file, message.line);
            }
        }

        /// <summary>The console level for a compiler message, or null for plain information, which only adds noise.</summary>
        public static LogLevel? Level(CompilerMessageType type) {
            switch (type) {
                case CompilerMessageType.Error: return LogLevel.Error;
                case CompilerMessageType.Warning: return LogLevel.Warning;
                default: return null;
            }
        }

        private static void Save() {
            ConsoleStore.Save(ConsoleBuffer.Shared, ConsoleStore.DefaultPath);
        }

        private static void OnPlayModeChanged(PlayModeStateChange change) {
            if (change == PlayModeStateChange.ExitingEditMode && ClearOnPlay) ConsoleBuffer.Shared.Clear();
        }
    }
}
