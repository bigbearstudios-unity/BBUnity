using System;
using UnityEngine;

namespace BBUnity.Content {

    /// <summary>
    /// A serializable reference to an asset that is loaded when needed rather than with whatever holds it. It carries the
    /// direct object (used by the Direct provider) or the key (used by a keyed provider), never both. Nothing may assume
    /// the asset is loaded: load it through <see cref="ContentService"/> with an owner, and keep it only as long as that
    /// owner.
    /// </summary>
    [Serializable]
    public struct AssetRef<T> where T : UnityEngine.Object {

        // Bumped when a field is added, so a migration can tell old data from new.
        private const int CurrentVersion = 1;

        [SerializeField] private int _version;
        [SerializeField] private T _asset;
        [SerializeField] private string _key;

        public AssetRef(T asset) {
            _version = CurrentVersion;
            _asset = asset;
            _key = null;
        }

        public static AssetRef<T> FromKey(string key) {
            var reference = new AssetRef<T>();
            reference._version = CurrentVersion;
            reference._key = key;
            return reference;
        }

        /// <summary>The direct object, or null when the reference is keyed or empty. For the Direct provider and the editor, not for gameplay.</summary>
        public T Asset => _asset;

        public string Key => _key;

        public int Version => _version;

        public bool IsDirect => _asset != null;

        public bool HasValue => _asset != null || !string.IsNullOrEmpty(_key);

        public ContentAddress ToAddress() {
            return new ContentAddress(_asset, _key, typeof(T));
        }

        /// <summary>Loads through <c>Game.Content</c>. The same as <see cref="ContentService.LoadAsync{T}"/>.</summary>
        public ContentHandle<T> LoadAsync(IContentOwner owner) {
            return Game.Content.LoadAsync(this, owner);
        }

        public static implicit operator AssetRef<T>(T asset) {
            return new AssetRef<T>(asset);
        }
    }
}
