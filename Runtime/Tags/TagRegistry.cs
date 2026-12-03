using System;
using System.Collections.Generic;
using BBUnity.Diagnostics;
using BBUnity.Identity;

namespace BBUnity.Tags {

    /// <summary>
    /// Gives every tag a dense number, so an entity's tags are a bitset and testing one costs a bit read. Tags are
    /// numbered in the order they are added; a tag added later (a pack that loads afterwards, or a tag first seen at run
    /// time) takes the next number and <b>never renumbers an existing one</b>, so bitsets built earlier stay valid and only
    /// grow. For each tag it keeps the bits of the tag and all its parents, so "has Elemental" is true for a carrier of
    /// <c>Fire</c> with one OR at write time and one read at query time.
    /// </summary>
    public sealed class TagRegistry {

        /// <summary>How deep a parent chain may go. A longer one (or a cycle) is cut off and reported.</summary>
        public const int MaximumDepth = 64;

        private readonly Dictionary<TagDefinition, int> _indexes = new Dictionary<TagDefinition, int>();
        private readonly List<TagDefinition> _tags = new List<TagDefinition>();
        private readonly List<ulong[]> _ancestorBits = new List<ulong[]>();

        public int Count => _tags.Count;

        /// <summary>How many 64-bit words a bitset needs to hold every tag so far.</summary>
        public int Words => (_tags.Count + 63) / 64;

        /// <summary>The number of the tag, or -1 if it has not been added.</summary>
        public int IndexOf(TagDefinition tag) {
            int index;
            return tag != null && _indexes.TryGetValue(tag, out index) ? index : -1;
        }

        public TagDefinition TagAt(int index) {
            return _tags[index];
        }

        /// <summary>The bits of the tag and its parents. Shorter than <see cref="Words"/> for an old tag: a missing word is zero.</summary>
        public ulong[] AncestorBits(int index) {
            return _ancestorBits[index];
        }

        /// <summary>Adds the tag (and its parents first) if it is new, and returns its number.</summary>
        public int GetOrAdd(TagDefinition tag) {
            if (tag == null) throw new ArgumentNullException(nameof(tag));
            return Add(tag, 0);
        }

        /// <summary>Adds every tag in the definition registry, in a fixed order (by id) so the numbering repeats between runs.</summary>
        public void AddFrom(DefinitionRegistry definitions) {
            if (definitions == null) throw new ArgumentNullException(nameof(definitions));
            var found = new List<TagDefinition>();
            foreach (var entry in definitions.Entries) {
                var tag = entry.Definition as TagDefinition;
                if (tag != null) found.Add(tag);
            }
            found.Sort((a, b) => a.Id.Hash.CompareTo(b.Id.Hash));
            for (var i = 0; i < found.Count; i++) GetOrAdd(found[i]);
        }

        private int Add(TagDefinition tag, int depth) {
            int existing;
            if (_indexes.TryGetValue(tag, out existing)) return existing;

            // Parents get lower numbers than their children, so a tag's ancestor bits only name tags that already exist.
            var parentIndex = -1;
            if (tag.Parent != null) {
                if (depth >= MaximumDepth || tag.IsCyclic()) {
                    FailureHook.Error("The tag '" + tag.name + "' has a parent chain that loops or is longer than " + MaximumDepth + ". Its parent is ignored.");
                } else {
                    parentIndex = Add(tag.Parent, depth + 1);
                }
            }

            var index = _tags.Count;
            _indexes[tag] = index;
            _tags.Add(tag);

            var bits = new ulong[index / 64 + 1];
            if (parentIndex >= 0) {
                var parentBits = _ancestorBits[parentIndex];
                Array.Copy(parentBits, bits, parentBits.Length);
            }
            bits[index / 64] |= 1UL << (index % 64);
            _ancestorBits.Add(bits);
            return index;
        }
    }
}
