using System;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Identity {
    /// <summary>One definition in the registry and where it came from.</summary>
    public readonly struct DefinitionEntry {

        public DefinitionEntry(IIdentified definition, string source) {
            Definition = definition;
            Source = source;
        }

        public IIdentified Definition { get; }

        /// <summary>The base game (<see cref="DefinitionRegistry.BaseSource"/>) or the id of the content pack that added it.</summary>
        public string Source { get; }
    }

    /// <summary>
    /// Finds any definition by its id, so a save that says "the player has item X" can be resolved at runtime (a
    /// game-level service, <c>Game.Definitions</c>). Every entry records its source, the base game or a pack id, and
    /// a source can be added and removed while the game runs. An unknown id returns nothing and never throws; a
    /// duplicate id is refused and reported as an error naming both. Not thread safe.
    /// </summary>
    public sealed class DefinitionRegistry {

        public const string BaseSource = "base";

        private readonly Dictionary<UniqueId, DefinitionEntry> _entries = new Dictionary<UniqueId, DefinitionEntry>();

        public int Count => _entries.Count;

        public IEnumerable<DefinitionEntry> Entries => _entries.Values;

        /// <summary>
        /// Registers a definition under its id with the source that provided it. Returns false for an invalid or
        /// runtime-only id, and for an id that is already taken (the error names both definitions).
        /// </summary>
        public bool Register(IIdentified definition, string source = BaseSource) {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (string.IsNullOrEmpty(source)) throw new ArgumentException("A definition needs a source.", nameof(source));
            var id = definition.Id;
            if (!id.IsPersistent) {
                Diagnostics.FailureHook.Error("The definition " + IdentityRegistry.Describe(definition) + " has no saved id, so it cannot be registered.");
                return false;
            }

            DefinitionEntry existing;
            if (_entries.TryGetValue(id, out existing) && !ReferenceEquals(existing.Definition, definition)) {
                Diagnostics.FailureHook.Error("Duplicate definition id '" + id + "': " + IdentityRegistry.Describe(existing.Definition) + " (" + existing.Source + ") and "
                    + IdentityRegistry.Describe(definition) + " (" + source + "). The second one is not registered.");
                return false;
            }
            _entries[id] = new DefinitionEntry(definition, source);
            return true;
        }

        public IIdentified Find(UniqueId id) {
            DefinitionEntry entry;
            return _entries.TryGetValue(id, out entry) ? entry.Definition : null;
        }

        public T Find<T>(UniqueId id) where T : class, IIdentified {
            return Find(id) as T;
        }

        public bool TryFind(UniqueId id, out IIdentified definition) {
            definition = Find(id);
            return definition != null;
        }

        /// <summary>The source of the definition with this id, or null if it is not registered.</summary>
        public string SourceOf(UniqueId id) {
            DefinitionEntry entry;
            return _entries.TryGetValue(id, out entry) ? entry.Source : null;
        }

        /// <summary>Removes the definition. Returns false if it is not registered.</summary>
        public bool Unregister(UniqueId id) {
            return _entries.Remove(id);
        }

        /// <summary>Removes every definition that came from the source (a pack being unloaded). Returns how many went.</summary>
        public int RemoveSource(string source) {
            var doomed = new List<UniqueId>();
            foreach (var pair in _entries) {
                if (string.Equals(pair.Value.Source, source, StringComparison.Ordinal)) doomed.Add(pair.Key);
            }
            for (var i = 0; i < doomed.Count; i++) _entries.Remove(doomed[i]);
            return doomed.Count;
        }

        public void Clear() {
            _entries.Clear();
        }
    }
}
