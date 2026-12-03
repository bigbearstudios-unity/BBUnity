using System;
using System.Collections.Generic;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Combat.Reactions {

    /// <summary>
    /// One row of a <see cref="HitReactionTable"/>: "when a hit like this lands on a receiver like this, push it like this". The three
    /// conditions are all optional; a row with none is the default for every hit.
    /// </summary>
    [Serializable]
    public sealed class HitReaction {

        [SerializeField, Tooltip("What the hit must carry (Heavy, Fire). Empty matches any hit.")] private TagQuery _attack;
        [SerializeField, Tooltip("What the receiver's tags must be once the hit has landed (not Staggered). Empty matches any receiver.")] private TagQuery _receiver;
        [SerializeField, Tooltip("Tags the hit must have just given the receiver (Flinched, from poise). Any one is enough. Empty matches every hit, flinching or not.")] private TagSet _gained;
        [SerializeField, Tooltip("A share of the push for this receiver: 1 is the full push, 0 takes none (a statue).")] private float _scale = 1f;
        [SerializeField] private KnockbackSettings _knockback = new KnockbackSettings();

        public HitReaction() { }

        public HitReaction(KnockbackSettings knockback, TagQuery attack = default, TagQuery receiver = default, TagSet gained = default, float scale = 1f) {
            _knockback = knockback;
            _attack = attack;
            _receiver = receiver;
            _gained = gained;
            _scale = scale;
        }

        public TagQuery Attack => _attack;
        public TagQuery Receiver => _receiver;
        public TagSet Gained => _gained;
        public float Scale => _scale;
        public KnockbackSettings Knockback => _knockback;

        /// <summary>How many conditions the row has: the more, the more it wins over a general row.</summary>
        public int Specificity => _attack.Specificity + _receiver.Specificity + (_gained.IsEmpty ? 0 : 1);

        public bool Matches(IReadOnlyList<TagDefinition> hitTags, IReadOnlyList<TagDefinition> receiverTags, IReadOnlyList<TagDefinition> gained) {
            if (!_attack.Matches(hitTags) || !_receiver.Matches(receiverTags)) return false;
            if (_gained.IsEmpty) return true;
            var wanted = _gained.Tags;
            for (var i = 0; i < wanted.Count; i++) {
                if (wanted[i] != null && TagQuery.Has(gained, wanted[i])) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// How a receiver moves when hit, as data: the most specific matching row (the one with the most conditions; the earliest wins a
    /// tie) gives the push. It sits on the <see cref="DamageProfileDefinition"/>. Knockback is movement and a stagger is state:
    /// they are independent, so a row can push without interrupting, and an interrupt needs no row.
    /// </summary>
    [Serializable]
    public sealed class HitReactionTable {

        [SerializeField] private List<HitReaction> _reactions = new List<HitReaction>();

        public IReadOnlyList<HitReaction> Reactions => _reactions;

        public HitReactionTable Add(HitReaction reaction) {
            _reactions.Add(reaction);
            return this;
        }

        /// <summary>The most specific row that matches, or null.</summary>
        public HitReaction Resolve(IReadOnlyList<TagDefinition> hitTags, IReadOnlyList<TagDefinition> receiverTags, IReadOnlyList<TagDefinition> gained) {
            HitReaction best = null;
            for (var i = 0; i < _reactions.Count; i++) {
                var row = _reactions[i];
                if (row == null || !row.Matches(hitTags, receiverTags, gained)) continue;
                if (best == null || row.Specificity > best.Specificity) best = row;
            }
            return best;
        }
    }
}
