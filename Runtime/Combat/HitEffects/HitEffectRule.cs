using UnityEngine;

using System.Collections.Generic;
using BBUnity.Tags;

namespace BBUnity.Combat.HitEffects {

    /// <summary>
    /// One row of a HitEffectTable: "when a hit carrying these attack tags lands on a receiver
    /// with these surface tags, play these effects". Either list can be empty, meaning "any" — a
    /// row with both empty is the default that applies when nothing more specific does.
    /// </summary>
    [System.Serializable]
    public class HitEffectRule {

        // From before the rows were TagQueries. The tag migration moves them into _attack and _receiver and empties them.
        [SerializeField, HideInInspector]
        private List<TagDefinition> _attackTags = new List<TagDefinition>();

        [SerializeField, HideInInspector]
        private List<TagDefinition> _receiverTags = new List<TagDefinition>();

        [SerializeField, Tooltip("What the hit must carry (e.g. Fire). Empty matches any hit.")]
        private TagQuery _attack;

        [SerializeField, Tooltip("What the receiver's surface must have (e.g. Foliage). Empty matches any receiver.")]
        private TagQuery _receiver;

        [SerializeField]
        private HitEffectList _effects = new HitEffectList();

        /// <summary>What the hit must carry.</summary>
        public TagQuery Attack {
            get { return WithLegacy(_attack, _attackTags); }
        }

        /// <summary>What the receiver's surface must have.</summary>
        public TagQuery Receiver {
            get { return WithLegacy(_receiver, _receiverTags); }
        }

        public HitEffectList Effects {
            get { return _effects; }
        }

        /// <summary>
        /// How many tags this row asks for: the more it has, the more specific it is, and the more it wins over a
        /// general row.
        /// </summary>
        public int Specificity {
            get { return Attack.Specificity + Receiver.Specificity; }
        }

        /// <summary>
        /// Both are tag queries (all, any and none), and parents count, so a row asking for Elemental matches a Fire hit.
        /// </summary>
        public bool Matches(IReadOnlyList<TagDefinition> attackTags, IReadOnlyList<TagDefinition> surfaceTags) {
            return Attack.Matches(attackTags) && Receiver.Matches(surfaceTags);
        }

        // Legacy lists were "must have all".
        private static TagQuery WithLegacy(TagQuery query, List<TagDefinition> legacy) {
            if (legacy == null || legacy.Count == 0) { return query; }
            return new TagQuery(TagSet.Combine(query.All, legacy), query.Any, query.None);
        }
    }
}
