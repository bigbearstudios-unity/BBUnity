using System;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Identity {
    /// <summary>
    /// The generated list of every definition in the project, so the game can load them at boot as one group and
    /// resolve any id (a build has no asset GUIDs and no Resources folder). Built by the editor tool
    /// <c>BBUnity &gt; Identity &gt; Rebuild Definition Registry</c>; never edit it by hand. The ids are read from the
    /// definitions themselves, so there is only one copy of each id.
    /// </summary>
    [CreateAssetMenu(menuName = "BBUnity/Identity/Definition Registry", fileName = "DefinitionRegistry")]
    public sealed class DefinitionRegistryAsset : ScriptableObject {

        [Serializable]
        public struct Entry {
            public ScriptableObject Definition;
            public string Source;
        }

        [SerializeField] private List<Entry> _entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => _entries;

        public void SetEntries(IEnumerable<Entry> entries) {
            _entries = new List<Entry>(entries);
        }

        /// <summary>Registers every listed definition with its source. Entries that are missing or are not identified are skipped.</summary>
        public int Populate(DefinitionRegistry registry) {
            if (registry == null) throw new ArgumentNullException(nameof(registry));
            var added = 0;
            for (var i = 0; i < _entries.Count; i++) {
                var identified = _entries[i].Definition as IIdentified;
                if (identified == null) continue;
                if (registry.Register(identified, string.IsNullOrEmpty(_entries[i].Source) ? DefinitionRegistry.BaseSource : _entries[i].Source)) added++;
            }
            return added;
        }
    }
}
