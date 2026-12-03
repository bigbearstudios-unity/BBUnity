using System;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Editor.Migrations {

    /// <summary>
    /// The project's record of which migrations have been applied, kept as an asset so a teammate who pulls the
    /// project sees the same history and does not run them again.
    /// </summary>
    public sealed class MigrationRecordAsset : ScriptableObject {

        [Serializable]
        public struct Entry {
            public string Id;
            public string Description;
            public string AppliedUtc;
            public int ChangeCount;
        }

        [SerializeField] private List<Entry> _entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => _entries;

        public bool Has(string id) {
            for (var i = 0; i < _entries.Count; i++) {
                if (_entries[i].Id == id) return true;
            }
            return false;
        }

        public void Add(string id, string description, int changeCount) {
            if (Has(id)) return;
            _entries.Add(new Entry { Id = id, Description = description, AppliedUtc = DateTime.UtcNow.ToString("o"), ChangeCount = changeCount });
        }
    }
}
