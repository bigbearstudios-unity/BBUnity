using System;
using System.Globalization;
using UnityEngine;

namespace BBUnity.Identity {
    /// <summary>
    /// An identifier that stays the same across saves, scene reloads and builds. It has two forms
    /// (<see cref="UniqueIdKind"/>):
    /// <list type="bullet">
    /// <item><b>Saved:</b> its text is the source of truth, and the form a person sees, types and edits: a generated
    /// GUID, a readable key such as <c>Boss_Dracula</c>, or an id derived from a parent
    /// (<c>base.dracula/drop#3</c>). A precomputed 64-bit hash of the text makes comparison and dictionary keys fast.</item>
    /// <item><b>RuntimeOnly:</b> a 64-bit value for sources that live only in memory (a status effect instance, a
    /// modifier source). Holds no text, so creating one allocates nothing. <see cref="ToSaveString"/> throws.</item>
    /// </list>
    /// A runtime-only id is never equal to a saved one, whatever its value. The derived text format
    /// (<c>parent/spawnKey#counter</c>) is part of the saved-data contract.
    /// <para>
    /// <b>Pack rule:</b> a readable id from a content pack is <c>&lt;pack&gt;.&lt;key&gt;</c>
    /// (<c>base.iron_sword</c>), so two packs can define the same key. Generated GUIDs need no prefix, and an id
    /// derived from a parent takes the parent's.
    /// </para>
    /// </summary>
    [Serializable]
    public struct UniqueId : IEquatable<UniqueId>, ISerializationCallbackReceiver {

        private const char DerivationSeparator = '/';
        private const char CounterSeparator = '#';

        // The saved form. Unity serializes only this; kind and hash are rebuilt after loading.
        [SerializeField] private string _text;

        [NonSerialized] private UniqueIdKind _kind;
        [NonSerialized] private ulong _hash;

        private UniqueId(UniqueIdKind kind, ulong hash, string text) {
            _kind = kind;
            _hash = hash;
            _text = text;
        }

        public UniqueIdKind Kind { get { return _kind; } }

        /// <summary>True for any id except the default value.</summary>
        public bool IsValid { get { return _kind != UniqueIdKind.None; } }

        /// <summary>True for a saved id: one that can be written to a save.</summary>
        public bool IsPersistent { get { return _kind == UniqueIdKind.Saved; } }

        /// <summary>The 64-bit hash used for comparison and dictionary keys. For a runtime-only id, its value.</summary>
        public ulong Hash { get { return _hash; } }

        /// <summary>The text of a saved id; null for the other forms.</summary>
        public string Text { get { return _kind == UniqueIdKind.Saved ? _text : null; } }

        // ----- Creation -----

        /// <summary>A new generated id (a GUID). Not for hot paths: it allocates.</summary>
        public static UniqueId New() {
            return FromText(Guid.NewGuid().ToString("N"));
        }

        /// <summary>A readable id. The key must not be empty and must not contain <c>/</c> or <c>#</c>.</summary>
        public static UniqueId FromKey(string key) {
            CheckKey(key, nameof(key));
            return FromText(key);
        }

        /// <summary>A readable id from a content pack: <c>&lt;pack&gt;.&lt;key&gt;</c>. A pack id cannot contain a dot.</summary>
        public static UniqueId FromKey(string packId, string key) {
            if (string.IsNullOrEmpty(packId)) throw new ArgumentException("A pack id cannot be empty.", nameof(packId));
            if (packId.IndexOf('.') >= 0) throw new ArgumentException("A pack id cannot contain a dot.", nameof(packId));
            CheckKey(packId, nameof(packId));
            CheckKey(key, nameof(key));
            return FromText(packId + "." + key);
        }

        /// <summary>A runtime-only id from a 64-bit value. Allocation free; never saved.</summary>
        public static UniqueId RuntimeOnly(ulong value) {
            return new UniqueId(UniqueIdKind.RuntimeOnly, value, null);
        }

        /// <summary>
        /// The id of the <paramref name="counter"/>th thing spawned from <paramref name="parent"/> under
        /// <paramref name="spawnKey"/>, written <c>parent/spawnKey#counter</c>. The same inputs always give the same
        /// id, and spawn keys count independently of one another. It allocates the text, so it belongs at spawn and
        /// level-build time, not per frame. The parent and the key must be saved ids.
        /// </summary>
        public static UniqueId Derive(UniqueId parent, UniqueId spawnKey, int counter) {
            if (!spawnKey.IsPersistent) throw new ArgumentException("A spawn key must be a saved id.", nameof(spawnKey));
            return DeriveFrom(parent, spawnKey._text, counter);
        }

        /// <summary>As <see cref="Derive(UniqueId, UniqueId, int)"/>, with the spawn key given as text (a table entry name).</summary>
        public static UniqueId Derive(UniqueId parent, string spawnKey, int counter) {
            CheckKey(spawnKey, nameof(spawnKey));
            return DeriveFrom(parent, spawnKey, counter);
        }

        private static UniqueId DeriveFrom(UniqueId parent, string spawnKey, int counter) {
            if (!parent.IsPersistent) throw new ArgumentException("A derived id needs a saved parent.", nameof(parent));
            if (counter < 0) throw new ArgumentOutOfRangeException(nameof(counter));
            return FromText(parent._text + DerivationSeparator + spawnKey + CounterSeparator + counter.ToString(CultureInfo.InvariantCulture));
        }

        private static UniqueId FromText(string text) {
            return new UniqueId(UniqueIdKind.Saved, StableHash.Hash(text), text);
        }

        private static void CheckKey(string key, string parameter) {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("An id key cannot be empty.", parameter);
            if (key.IndexOf(DerivationSeparator) >= 0 || key.IndexOf(CounterSeparator) >= 0) {
                throw new ArgumentException("An id key cannot contain '/' or '#'.", parameter);
            }
        }

        // ----- Saving -----

        /// <summary>
        /// The text written to a save: empty for no id, the saved text otherwise. Throws for a runtime-only id,
        /// which must never be saved.
        /// </summary>
        public string ToSaveString() {
            switch (_kind) {
                case UniqueIdKind.None: return string.Empty;
                case UniqueIdKind.Saved: return _text;
                default: throw new InvalidOperationException("A runtime-only UniqueId is never saved.");
            }
        }

        /// <summary>Reads text written by <see cref="ToSaveString"/>. Empty text gives the default (no id).</summary>
        public static UniqueId Parse(string text) {
            return string.IsNullOrEmpty(text) ? default(UniqueId) : FromText(text);
        }

        // ----- Pack rule -----

        // The text before the first '/': the part an id derived from a parent inherits.
        private int RootLength {
            get {
                int slash = _text.IndexOf(DerivationSeparator);
                return slash < 0 ? _text.Length : slash;
            }
        }

        /// <summary>True when the id is a generated GUID, or is derived from one. Such an id needs no pack prefix.</summary>
        public bool IsGenerated {
            get { return _kind == UniqueIdKind.Saved && IsGuidText(_text, RootLength); }
        }

        /// <summary>The pack id of a readable saved id (<c>shadowcrypt</c> in <c>shadowcrypt.iron_sword</c>), or null.</summary>
        public string Pack {
            get {
                if (_kind != UniqueIdKind.Saved) return null;
                int root = RootLength;
                if (IsGuidText(_text, root)) return null;
                int dot = _text.IndexOf('.', 0, root);
                return dot > 0 ? _text.Substring(0, dot) : null;
            }
        }

        /// <summary>The text without its pack prefix, or the whole text when there is no prefix. Null unless saved.</summary>
        public string Key {
            get {
                if (_kind != UniqueIdKind.Saved) return null;
                string pack = Pack;
                return pack == null ? _text : _text.Substring(pack.Length + 1);
            }
        }

        /// <summary>True for a saved id that starts with <c>&lt;packId&gt;.</c>. Allocation free.</summary>
        public bool HasPackPrefix(string packId) {
            if (_kind != UniqueIdKind.Saved || string.IsNullOrEmpty(packId)) return false;
            return _text.Length > packId.Length + 1
                && _text[packId.Length] == '.'
                && string.CompareOrdinal(_text, 0, packId, 0, packId.Length) == 0;
        }

        /// <summary>
        /// Whether this id is allowed in a definition from the pack <paramref name="packId"/>: a generated id always
        /// is; a readable id must carry the pack prefix. An unprefixed readable id is a validation error.
        /// </summary>
        public bool IsValidForPack(string packId) {
            return IsGenerated || HasPackPrefix(packId);
        }

        private static bool IsGuidText(string text, int length) {
            if (length != 32) return false;
            for (int i = 0; i < 32; i++) {
                char c = text[i];
                bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
                if (!hex) return false;
            }
            return true;
        }

        // ----- Equality -----

        public bool Equals(UniqueId other) {
            if (_kind != other._kind || _hash != other._hash) return false;
            return _kind != UniqueIdKind.Saved || string.Equals(_text, other._text, StringComparison.Ordinal);
        }

        public override bool Equals(object obj) {
            return obj is UniqueId && Equals((UniqueId)obj);
        }

        public override int GetHashCode() {
            ulong h = _hash;
            int code = (int)(h ^ (h >> 32));
            return _kind == UniqueIdKind.RuntimeOnly ? ~code : code;
        }

        public static bool operator ==(UniqueId a, UniqueId b) { return a.Equals(b); }
        public static bool operator !=(UniqueId a, UniqueId b) { return !a.Equals(b); }

        public override string ToString() {
            switch (_kind) {
                case UniqueIdKind.None: return "(none)";
                case UniqueIdKind.RuntimeOnly: return "runtime:" + _hash.ToString("x16", CultureInfo.InvariantCulture);
                default: return _text;
            }
        }

        // ----- Unity serialization -----

        void ISerializationCallbackReceiver.OnBeforeSerialize() {
            // Only saved ids are written. A runtime-only id is not meant to be in serialized data.
            if (_kind != UniqueIdKind.Saved) _text = null;
        }

        void ISerializationCallbackReceiver.OnAfterDeserialize() {
            UniqueId parsed = Parse(_text);
            _kind = parsed._kind;
            _hash = parsed._hash;
            _text = parsed._text;
        }
    }
}
