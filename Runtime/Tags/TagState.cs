using System;
using System.Collections.Generic;
using BBUnity.Events;
using BBUnity.Identity;

namespace BBUnity.Tags {

    /// <summary>
    /// The tags of one entity (the <c>TagState</c> of its <see cref="Entities.EntityModel"/>), as plain C# with no scene.
    /// A tag is present while at least one <b>source</b> holds it, and a source is a <see cref="UniqueId"/> (an item, a
    /// status effect, the entity itself for a permanent tag), so a status effect that expires cannot remove a tag an
    /// equipped item also gives, and <see cref="RemoveAll"/> cleans up everything one source added.
    /// <para>
    /// Presence is a bitset over the <see cref="TagRegistry"/>'s numbers, plus a second bitset that also holds every parent
    /// of a present tag, so <see cref="Has"/> and <see cref="Matches"/> are bit reads and allocate nothing.
    /// <see cref="Added"/> and <see cref="Removed"/> fire only when a tag goes between absent and present, not on every
    /// count change; the bus events <see cref="TagAdded"/> and <see cref="TagRemoved"/> also fire only for tags with the
    /// bus flag.
    /// </para>
    /// </summary>
    public sealed class TagState {

        private readonly TagRegistry _registry;
        private readonly EventBus _events;
        private readonly UniqueId _owner;
        private readonly List<List<UniqueId>> _sources = new List<List<UniqueId>>();
        private ulong[] _present = new ulong[1];
        private ulong[] _effective = new ulong[1];

        /// <param name="registry">The numbering of tags. The state adds a tag to it the first time it sees it.</param>
        /// <param name="owner">The entity's id, carried on the bus events.</param>
        /// <param name="events">The game bus for tags with the bus flag, or null to publish nothing.</param>
        public TagState(TagRegistry registry, UniqueId owner, EventBus events = null) {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _owner = owner;
            _events = events;
        }

        /// <summary>Raised when a tag goes from absent to present. Always raised, whatever the bus flag.</summary>
        public event Action<TagDefinition> Added;

        /// <summary>Raised when a tag goes from present to absent. Always raised, whatever the bus flag.</summary>
        public event Action<TagDefinition> Removed;

        /// <summary>True while the tag, or a tag below it in the hierarchy, is present.</summary>
        public bool Has(TagDefinition tag) {
            var index = _registry.IndexOf(tag);
            return index >= 0 && Bit(_effective, index);
        }

        /// <summary>True if the entity's tags satisfy the query (all, any and none, with parents counted).</summary>
        public bool Matches(TagQuery query) {
            var all = query.All.Tags;
            for (var i = 0; i < all.Count; i++) {
                if (all[i] != null && !Has(all[i])) return false;
            }

            var any = query.Any.Tags;
            if (any.Count > 0) {
                var found = false;
                for (var i = 0; i < any.Count && !found; i++) found = any[i] != null && Has(any[i]);
                if (!found) return false;
            }

            var none = query.None.Tags;
            for (var i = 0; i < none.Count; i++) {
                if (none[i] != null && Has(none[i])) return false;
            }
            return true;
        }

        /// <summary>How many sources hold this exact tag (not its children).</summary>
        public int SourceCount(TagDefinition tag) {
            var index = _registry.IndexOf(tag);
            return index >= 0 && index < _sources.Count && _sources[index] != null ? _sources[index].Count : 0;
        }

        /// <summary>
        /// Gives the tag a source. Returns true if this source was new for the tag (the same source twice counts once).
        /// If it is the first source the tag becomes present.
        /// </summary>
        public bool Add(TagDefinition tag, UniqueId source) {
            if (tag == null) throw new ArgumentNullException(nameof(tag));
            var index = _registry.GetOrAdd(tag);
            Grow();
            var sources = SourcesAt(index, true);
            if (sources.Contains(source)) return false;
            sources.Add(source);
            if (sources.Count > 1) return true;

            _present[index / 64] |= 1UL << (index % 64);
            RebuildEffective();
            Raise(tag, true);
            return true;
        }

        /// <summary>Takes this source's hold on the tag away. Returns false if it held none. The tag stays while other sources hold it.</summary>
        public bool Remove(TagDefinition tag, UniqueId source) {
            var index = _registry.IndexOf(tag);
            if (index < 0 || index >= _sources.Count) return false;
            var sources = _sources[index];
            if (sources == null || !sources.Remove(source)) return false;
            if (sources.Count > 0) return true;

            _present[index / 64] &= ~(1UL << (index % 64));
            RebuildEffective();
            Raise(tag, false);
            return true;
        }

        /// <summary>
        /// Removes everything this source added: the cleanup for an unequipped item or an expired status effect. Tags that
        /// lose their last source leave (and raise their events) once all of them have been removed.
        /// </summary>
        public void RemoveAll(UniqueId source) {
            List<TagDefinition> left = null;
            for (var index = 0; index < _sources.Count; index++) {
                var sources = _sources[index];
                if (sources == null || !sources.Remove(source) || sources.Count > 0) continue;
                _present[index / 64] &= ~(1UL << (index % 64));
                if (left == null) left = new List<TagDefinition>();
                left.Add(_registry.TagAt(index));
            }
            if (left == null) return;

            RebuildEffective();
            for (var i = 0; i < left.Count; i++) Raise(left[i], false);
        }

        /// <summary>Removes every tag and source without raising anything. For an entity that is being destroyed.</summary>
        public void Clear() {
            for (var i = 0; i < _sources.Count; i++) _sources[i]?.Clear();
            Array.Clear(_present, 0, _present.Length);
            Array.Clear(_effective, 0, _effective.Length);
        }

        /// <summary>
        /// How many distinct tags the entity carries that are one of <paramref name="roots"/> or sit below one of them. A tag
        /// is counted once even if several roots cover it, so listing <c>Debuff</c> counts each debuff carried.
        /// </summary>
        public int CountUnder(IReadOnlyList<TagDefinition> roots) {
            var count = 0;
            for (var index = 0; index < _registry.Count && index / 64 < _present.Length; index++) {
                if (!Bit(_present, index)) continue;
                var tag = _registry.TagAt(index);
                for (var i = 0; i < roots.Count; i++) {
                    if (roots[i] != null && tag.IsOrDescendsFrom(roots[i])) { count++; break; }
                }
            }
            return count;
        }

        /// <summary>Copies the tags that are present (not their parents) into the list, for an inspector or a debugger.</summary>
        public void CopyPresentTo(List<TagDefinition> result) {
            for (var index = 0; index < _registry.Count && index / 64 < _present.Length; index++) {
                if (Bit(_present, index)) result.Add(_registry.TagAt(index));
            }
        }

        /// <summary>Copies the sources that hold a tag into the list, for an inspector or a debugger.</summary>
        public void CopySourcesTo(TagDefinition tag, List<UniqueId> result) {
            var index = _registry.IndexOf(tag);
            if (index >= 0 && index < _sources.Count && _sources[index] != null) result.AddRange(_sources[index]);
        }

        private List<UniqueId> SourcesAt(int index, bool create) {
            while (_sources.Count <= index) _sources.Add(null);
            if (_sources[index] == null && create) _sources[index] = new List<UniqueId>(2);
            return _sources[index];
        }

        // A tag added to the registry after this state was made needs a wider bitset; the old bits keep their numbers.
        private void Grow() {
            var words = _registry.Words;
            if (_present.Length >= words) return;
            Array.Resize(ref _present, words);
            Array.Resize(ref _effective, words);
        }

        // The effective set is the present tags plus all their parents, rebuilt on a 0<->1 change only.
        private void RebuildEffective() {
            Array.Clear(_effective, 0, _effective.Length);
            for (var index = 0; index < _registry.Count && index / 64 < _present.Length; index++) {
                if (!Bit(_present, index)) continue;
                var bits = _registry.AncestorBits(index);
                for (var word = 0; word < bits.Length; word++) _effective[word] |= bits[word];
            }
        }

        private static bool Bit(ulong[] bits, int index) {
            var word = index / 64;
            return word < bits.Length && (bits[word] & (1UL << (index % 64))) != 0;
        }

        private void Raise(TagDefinition tag, bool added) {
            if (added) {
                Added?.Invoke(tag);
                if (tag.PublishOnBus && _events != null) _events.Publish(new TagAdded(_owner, tag));
            } else {
                Removed?.Invoke(tag);
                if (tag.PublishOnBus && _events != null) _events.Publish(new TagRemoved(_owner, tag));
            }
        }
    }
}
