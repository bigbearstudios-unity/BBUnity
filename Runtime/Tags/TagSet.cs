using System;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Tags {

    /// <summary>
    /// A small serializable list of tags, for definitions (an attack's tags, a combatant's surface tags). It carries no
    /// counts; matching is <see cref="TagQuery"/>'s job.
    /// </summary>
    [Serializable]
    public struct TagSet {

        [SerializeField] private List<TagDefinition> _tags;

        public TagSet(IEnumerable<TagDefinition> tags) {
            _tags = tags == null ? null : new List<TagDefinition>(tags);
        }

        /// <summary>
        /// The set plus a legacy list from before the field became a <see cref="TagSet"/>. The list is empty once the tag
        /// migration has run, and then the set itself comes back with no copy.
        /// </summary>
        public static TagSet Combine(TagSet set, List<TagDefinition> legacy) {
            if (legacy == null || legacy.Count == 0) return set;
            var all = new List<TagDefinition>(legacy);
            var current = set.Tags;
            for (var i = 0; i < current.Count; i++) {
                if (!all.Contains(current[i])) all.Add(current[i]);
            }
            return new TagSet(all);
        }

        public static TagSet Of(params TagDefinition[] tags) {
            return new TagSet(tags);
        }

        public IReadOnlyList<TagDefinition> Tags => _tags ?? (IReadOnlyList<TagDefinition>)Array.Empty<TagDefinition>();

        public int Count => _tags == null ? 0 : _tags.Count;

        public bool IsEmpty => Count == 0;

        /// <summary>True if the exact tag is listed (parents are not consulted; that is <see cref="TagQuery"/>).</summary>
        public bool Contains(TagDefinition tag) {
            return _tags != null && _tags.Contains(tag);
        }
    }
}
