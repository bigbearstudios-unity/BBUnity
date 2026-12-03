using System.Collections.Generic;

namespace BBUnity.Localization {
    /// <summary>
    /// Looks up the translation of a key for one locale. The service chains tables for the fallback order
    /// (pt-BR, then pt, then the source locale); a table only answers for its own locale.
    /// </summary>
    public interface ITextTable {
        bool TryGetText(string key, out string text);
    }

    /// <summary>A table held in memory. Useful for tests, tools and small fixed sets of text.</summary>
    public sealed class DictionaryTextTable : ITextTable {

        private readonly Dictionary<string, string> _entries = new Dictionary<string, string>();

        public DictionaryTextTable Add(string key, string text) {
            _entries[key] = text;
            return this;
        }

        public bool TryGetText(string key, out string text) {
            return _entries.TryGetValue(key, out text);
        }
    }
}
