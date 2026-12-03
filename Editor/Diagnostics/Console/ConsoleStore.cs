using System;
using System.Collections.Generic;
using System.IO;

using BBUnity.Diagnostics;
using BBUnity.Diagnostics.Console;
using UnityEngine;

namespace BBUnity.Editor.Diagnostics.Console {

    /// <summary>
    /// Saves the console history to a file before a domain reload and reads it back afterwards, so a recompile does not
    /// empty the BBUnity Console. The file is in <c>Library/</c>, so it is never committed.
    /// </summary>
    public static class ConsoleStore {

        /// <summary>How many of the newest lines are kept across a reload.</summary>
        public const int MaximumSaved = 2000;

        [Serializable]
        private sealed class StoredEntry {
            public double time;
            public string channel;
            public int level;
            public string message;
            public string stack;
            public int source;
            public bool exception;
        }

        [Serializable]
        private sealed class StoredFile {
            public List<StoredEntry> entries = new List<StoredEntry>();
        }

        public static string DefaultPath => Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? string.Empty, "Library", "BBUnity", "Console.json");

        public static void Save(ConsoleBuffer buffer, string path) {
            try {
                var all = buffer.Snapshot();
                var file = new StoredFile();
                for (var i = Math.Max(0, all.Count - MaximumSaved); i < all.Count; i++) {
                    var entry = all[i];
                    file.entries.Add(new StoredEntry {
                        time = entry.Time,
                        channel = entry.Channel,
                        level = (int)entry.Level,
                        message = entry.Message,
                        stack = entry.StackTrace,
                        source = (int)entry.Source,
                        exception = entry.IsException,
                    });
                }
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonUtility.ToJson(file));
            }
            catch (IOException exception) {
                BBUnity.Diagnostics.FailureHook.Exception(exception);
            }
            catch (UnauthorizedAccessException exception) {
                BBUnity.Diagnostics.FailureHook.Exception(exception);
            }
        }

        /// <summary>The saved lines, or an empty list when there is no file or it cannot be read.</summary>
        public static List<ConsoleEntry> Load(string path) {
            var result = new List<ConsoleEntry>();
            try {
                if (!File.Exists(path)) return result;
                var file = JsonUtility.FromJson<StoredFile>(File.ReadAllText(path));
                if (file == null || file.entries == null) return result;
                for (var i = 0; i < file.entries.Count; i++) {
                    var stored = file.entries[i];
                    result.Add(new ConsoleEntry(i + 1, stored.time, stored.channel, (LogLevel)stored.level, stored.message, stored.stack, (ConsoleSource)stored.source, stored.exception, default));
                }
            }
            catch (IOException exception) {
                BBUnity.Diagnostics.FailureHook.Exception(exception);
            }
            catch (UnauthorizedAccessException exception) {
                BBUnity.Diagnostics.FailureHook.Exception(exception);
            }
            catch (ArgumentException exception) {
                BBUnity.Diagnostics.FailureHook.Exception(exception);
            }
            return result;
        }
    }
}
