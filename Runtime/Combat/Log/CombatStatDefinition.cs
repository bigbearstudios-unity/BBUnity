using BBUnity.Conditions;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Combat.Log {

    /// <summary>What a custom stat listens for.</summary>
    public enum CombatStatEvent {
        /// <summary>The tracked entity lands a hit (the condition's Self is the attacker, Target the receiver).</summary>
        HitLanded,
        /// <summary>The tracked entity takes a hit (Self is the receiver, Target the attacker).</summary>
        HitTaken,
        /// <summary>The tracked entity kills something (Self is the killer, Target the dead).</summary>
        Kill,
        /// <summary>The tracked entity dies.</summary>
        Death,
        /// <summary>The tracked entity restores a statistic.</summary>
        Healed,
        /// <summary>The tracked entity uses an action.</summary>
        ActionUsed
    }

    /// <summary>What a matching event adds to the stat.</summary>
    public enum CombatStatValue {
        /// <summary>One.</summary>
        Count,
        /// <summary>The damage the hit did after mitigation and shields (the heal's amount for a heal).</summary>
        Dealt,
        /// <summary>The damage before mitigation.</summary>
        Raw,
        /// <summary>The damage beyond what the receiver had left.</summary>
        Overkill
    }

    public enum CombatStatAggregation {
        /// <summary>The values add up.</summary>
        Sum,
        /// <summary>The largest value so far ("most damage in one hit").</summary>
        Max
    }

    /// <summary>
    /// A stat a game defines as data: which event to listen for, an optional condition on the two entities (so "kills while airborne" is a stat with
    /// a tag condition), what value an event adds and how values combine. Register it with <see cref="CombatLog.Add"/>; it is counted for each scope
    /// and each tracked entity like the standard ones.
    /// </summary>
    [CreateAssetMenu(fileName = "CombatStat_", menuName = "BBUnity/Combat/Combat Stat Definition")]
    public sealed class CombatStatDefinition : NamedDefinition {

        [SerializeField] private CombatStatEvent _event = CombatStatEvent.HitLanded;
        [SerializeReference, Tooltip("Only events that pass count. Empty counts every event.")] private Condition _condition;
        [SerializeField] private CombatStatValue _value = CombatStatValue.Count;
        [SerializeField] private CombatStatAggregation _aggregation = CombatStatAggregation.Sum;

        public CombatStatEvent Event => _event;
        public Condition Condition => _condition;
        public CombatStatValue Value => _value;
        public CombatStatAggregation Aggregation => _aggregation;
    }
}
