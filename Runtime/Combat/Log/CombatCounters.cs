using System;
using System.Collections.Generic;

namespace BBUnity.Combat.Log {

    /// <summary>How long a set of counters lasts.</summary>
    public enum CombatScope {
        /// <summary>One fight: reset when a tracked entity goes in combat. The values stay readable after it ends, for a summary.</summary>
        Encounter,
        /// <summary>One run (a life, a dungeon): reset by <see cref="CombatLog.ResetRun"/>, which the run service calls when a run starts.</summary>
        Run,
        /// <summary>This play session.</summary>
        Session
    }

    /// <summary>The standard counters.</summary>
    public enum CombatStat {
        DamageDealt,
        DamageTaken,
        Healing,
        Kills,
        Deaths,
        /// <summary>The most damage one hit did (a maximum, not a sum).</summary>
        HighestHit,
        /// <summary>The longest run of hits inside the combo window (a maximum).</summary>
        LongestCombo,
        HitsLanded,
        HitsBlocked,
        HitsRefused,
        ActionsUsed
    }

    /// <summary>The numbers of one scope for one entity (or for everyone): the standard counters and any <see cref="CombatStatDefinition"/> a game added.</summary>
    public sealed class CombatCounters {

        private static readonly int StatCount = Enum.GetValues(typeof(CombatStat)).Length;

        private readonly float[] _values = new float[StatCount];
        private readonly Dictionary<CombatStatDefinition, float> _custom = new Dictionary<CombatStatDefinition, float>();

        public float Get(CombatStat stat) { return _values[(int)stat]; }

        public float Get(CombatStatDefinition stat) {
            float value;
            return _custom.TryGetValue(stat, out value) ? value : 0f;
        }

        internal void Add(CombatStat stat, float amount) { _values[(int)stat] += amount; }

        internal void Max(CombatStat stat, float value) { if (value > _values[(int)stat]) _values[(int)stat] = value; }

        internal void Apply(CombatStatDefinition stat, float value) {
            float current;
            _custom.TryGetValue(stat, out current);
            _custom[stat] = stat.Aggregation == CombatStatAggregation.Max ? Math.Max(current, value) : current + value;
        }

        internal void Reset() {
            Array.Clear(_values, 0, _values.Length);
            _custom.Clear();
        }
    }
}
