using UnityEngine;
using BBUnity.Statistics;
using BBUnity.Tags;

namespace BBUnity.Magnitudes {

    /// <summary>
    /// A fixed amount for each distinct tag the entity carries that is one of the listed tags or sits below one (+10 for every
    /// debuff it has: list <c>Debuff</c> and each debuff tag carried counts once). A tag counts once even if two listed
    /// entries cover it. With no entity in the context it counts none. The user of a tag-based magnitude resolves it
    /// again when a tag is added or removed (<c>TagState.Added</c> and <c>Removed</c>).
    /// </summary>
    [BBUnityMovedFrom(null, null, "PerTagCount")]
    [System.Serializable, System.ComponentModel.DisplayName("Per Tag Count")]
    public class PerTagCountMagnitude : Magnitude {

        [SerializeField]
        private TagSet _tags;

        [SerializeField]
        private float _amountPerTag = 1f;

        public PerTagCountMagnitude() { }

        public PerTagCountMagnitude(TagSet tags, float amountPerTag) {
            _tags = tags;
            _amountPerTag = amountPerTag;
        }

        public override int Resolve(StatisticController attacker) {
            return 0;
        }

        public override int Resolve(in MagnitudeContext context) {
            return Mathf.RoundToInt(ResolveFloat(context));
        }

        public override float ResolveFloat(in MagnitudeContext context) {
            if (context.Entity == null) return 0f;

            var count = context.Entity.Tags.CountUnder(_tags.Tags);
            return count * _amountPerTag;
        }
    }
}
