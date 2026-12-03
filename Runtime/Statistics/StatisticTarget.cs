using BBUnity.Tags;

namespace BBUnity.Statistics {

    /// <summary>
    /// What a modifier applies to: one statistic (for a resource, its maximum), or every statistic that carries a tag (all the
    /// statistics tagged <c>Resistance</c>, so one debuff lowers every resistance).
    /// </summary>
    public readonly struct StatisticTarget {

        private StatisticTarget(StatisticDefinition definition, TagDefinition tag) {
            Definition = definition;
            Tag = tag;
        }

        public static StatisticTarget Of(StatisticDefinition definition) {
            return new StatisticTarget(definition, null);
        }

        public static StatisticTarget WithTag(TagDefinition tag) {
            return new StatisticTarget(null, tag);
        }

        public StatisticDefinition Definition { get; }

        public TagDefinition Tag { get; }

        public bool IsTag => Tag != null;

        public bool Matches(StatisticDefinition candidate) {
            if (candidate == null) return false;
            return IsTag ? candidate.HasTag(Tag) : candidate == Definition;
        }
    }
}
