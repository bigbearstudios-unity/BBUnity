using System;
using UnityEngine;

namespace BBUnity.Localization {
    /// <summary>
    /// A piece of player-facing text: the source-language message plus a permanent text id (Localization.md).
    /// The id is created once, when the field is created, and never changes, so the translation key
    /// (<c>&lt;definition id&gt;.&lt;text id&gt;</c>) stays the same when a list of texts is reordered or an entry is
    /// inserted. Messages use the <see cref="MessageFormatter"/> syntax. Save files hold ids and arguments, never this text.
    /// <para>
    /// Create a field with <see cref="Create"/> (the inspector drawer does this when it adds a field). A copied entry
    /// carries the same id, so a duplicate inside one definition is fixed with <see cref="WithNewId"/>; the validator reports those.
    /// </para>
    /// </summary>
    [Serializable]
    public struct LocalizedText {

        [SerializeField] private string _textId;
        [SerializeField] private string _sourceText;
        [SerializeField] private string _note;
        [SerializeField] private int _maxLength;

        /// <summary>Creates a text with a new permanent id. The note is for translators; a maximum length of 0 means none.</summary>
        public static LocalizedText Create(string sourceText, string note = null, int maxLength = 0) {
            return new LocalizedText { _textId = NewId(), _sourceText = sourceText ?? string.Empty, _note = note ?? string.Empty, _maxLength = maxLength };
        }

        /// <summary>A new text id: eight lowercase hex characters.</summary>
        public static string NewId() {
            return Guid.NewGuid().ToString("N").Substring(0, 8);
        }

        public static bool IsValidId(string id) {
            if (id == null || id.Length != 8) return false;
            for (var i = 0; i < id.Length; i++) {
                var c = id[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            }
            return true;
        }

        public string TextId => _textId ?? string.Empty;

        /// <summary>The message in the authoring language.</summary>
        public string SourceText => _sourceText ?? string.Empty;

        /// <summary>A note for translators ("shown on the death screen").</summary>
        public string Note => _note ?? string.Empty;

        /// <summary>The longest translation that fits, or 0 for no limit. Used by export and validation.</summary>
        public int MaxLength => _maxLength;

        /// <summary>True if the text has a usable permanent id.</summary>
        public bool HasId => IsValidId(_textId);

        /// <summary>The same text with a fresh id, for a copied entry that must have its own translations.</summary>
        public LocalizedText WithNewId() {
            var copy = this;
            copy._textId = NewId();
            return copy;
        }

        public LocalizedText WithSource(string sourceText) {
            var copy = this;
            copy._sourceText = sourceText ?? string.Empty;
            return copy;
        }

        /// <summary>The translation key: <c>&lt;definition id&gt;.&lt;text id&gt;</c>.</summary>
        public string GetKey(string definitionId) {
            if (string.IsNullOrEmpty(definitionId)) throw new ArgumentException("A definition id is needed to build a key.", nameof(definitionId));
            return definitionId + "." + TextId;
        }

        /// <summary>The message to show: the table's translation of the key, or the source text if there is none.</summary>
        public string Resolve(string definitionId, ITextTable table) {
            string translated;
            if (table != null && table.TryGetText(GetKey(definitionId), out translated) && !string.IsNullOrEmpty(translated)) return translated;
            return SourceText;
        }

        public string Format(string definitionId, ITextTable table, MessageFormatter formatter, TextArguments arguments = default) {
            if (formatter == null) throw new ArgumentNullException(nameof(formatter));
            return formatter.Format(Resolve(definitionId, table), arguments);
        }

        public override string ToString() {
            return SourceText;
        }
    }
}
