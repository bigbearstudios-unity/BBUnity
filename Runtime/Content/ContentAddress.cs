using System;

namespace BBUnity.Content {

    /// <summary>What a provider is asked to load: the direct object (Direct mode), the key (keyed modes) and the type expected.</summary>
    public readonly struct ContentAddress {

        public ContentAddress(UnityEngine.Object direct, string key, Type assetType) {
            Direct = direct;
            Key = key;
            AssetType = assetType;
        }

        public UnityEngine.Object Direct { get; }

        public string Key { get; }

        public Type AssetType { get; }

        /// <summary>What two requests for the same asset share: the object itself, or the key.</summary>
        internal object CacheKey => Direct != null ? Direct : (object)Key;

        public override string ToString() {
            return Direct != null ? Direct.name : Key;
        }
    }
}
