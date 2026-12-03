using System;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Content {

    /// <summary>
    /// A reference to a level: its id and the scene that holds it, in place of a scene-name string. The Direct provider
    /// loads the scene by name; a keyed provider loads it by key. The level's own content is declared by its preload set.
    /// </summary>
    [Serializable]
    public struct LevelRef {

        [SerializeField] private UniqueId _levelId;
        [SerializeField] private string _sceneName;
        [SerializeField] private string _key;

        public LevelRef(UniqueId levelId, string sceneName, string key = null) {
            _levelId = levelId;
            _sceneName = sceneName;
            _key = key;
        }

        public UniqueId LevelId => _levelId;

        public string SceneName => _sceneName;

        public string Key => _key;

        public bool HasValue => !string.IsNullOrEmpty(_sceneName) || !string.IsNullOrEmpty(_key);
    }
}
