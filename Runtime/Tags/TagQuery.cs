using System;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Tags {

    /// <summary>
    /// A serializable test over tags: must have <b>all</b> of one set, <b>any</b> of another, and <b>none</b> of a third.
    /// An empty set imposes nothing, so an empty query matches everything. It is used wherever data needs to match
    /// (hit effect rules, modifier targets, conditions, entity queries). Parents count: a thing carrying <c>Fire</c> has
    /// <c>Elemental</c> when <c>Fire</c>'s parent is <c>Elemental</c>.
    /// </summary>
    [Serializable]
    public struct TagQuery {

        [SerializeField] private TagSet _all;
        [SerializeField] private TagSet _any;
        [SerializeField] private TagSet _none;

        public TagQuery(TagSet all, TagSet any = default, TagSet none = default) {
            _all = all;
            _any = any;
            _none = none;
        }

        public static TagQuery MustHave(params TagDefinition[] tags) {
            return new TagQuery(TagSet.Of(tags));
        }

        public TagSet All => _all;

        public TagSet Any => _any;

        public TagSet None => _none;

        public bool IsEmpty => _all.IsEmpty && _any.IsEmpty && _none.IsEmpty;

        /// <summary>How many tags the query names: the more, the more specific it is.</summary>
        public int Specificity => _all.Count + _any.Count + _none.Count;

        /// <summary>Tests a plain list of tags (a hit's tags, a surface list). Allocates nothing.</summary>
        public bool Matches(IReadOnlyList<TagDefinition> tags) {
            var all = _all.Tags;
            for (var i = 0; i < all.Count; i++) {
                if (all[i] != null && !Has(tags, all[i])) return false;
            }

            var any = _any.Tags;
            if (any.Count > 0) {
                var found = false;
                for (var i = 0; i < any.Count && !found; i++) {
                    found = any[i] != null && Has(tags, any[i]);
                }
                if (!found) return false;
            }

            var none = _none.Tags;
            for (var i = 0; i < none.Count; i++) {
                if (none[i] != null && Has(tags, none[i])) return false;
            }
            return true;
        }

        /// <summary>True if <paramref name="tags"/> contains <paramref name="wanted"/> or a tag whose parents include it.</summary>
        public static bool Has(IReadOnlyList<TagDefinition> tags, TagDefinition wanted) {
            if (tags == null || wanted == null) return false;
            for (var i = 0; i < tags.Count; i++) {
                if (tags[i] != null && tags[i].IsOrDescendsFrom(wanted)) return true;
            }
            return false;
        }
    }
}
