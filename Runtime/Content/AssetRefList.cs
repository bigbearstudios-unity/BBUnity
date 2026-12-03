using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Content {

    /// <summary>A list of references to assets of one type.</summary>
    [Serializable]
    public class AssetRefList<T> : IEnumerable<AssetRef<T>> where T : UnityEngine.Object {

        [SerializeField] private List<AssetRef<T>> _items = new List<AssetRef<T>>();

        public AssetRefList() { }

        public AssetRefList(IEnumerable<AssetRef<T>> items) {
            _items.AddRange(items);
        }

        public int Count => _items.Count;

        public AssetRef<T> this[int index] => _items[index];

        public void Add(AssetRef<T> item) {
            _items.Add(item);
        }

        public IEnumerator<AssetRef<T>> GetEnumerator() {
            return _items.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator() {
            return GetEnumerator();
        }
    }
}
