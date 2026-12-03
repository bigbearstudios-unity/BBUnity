using System;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>
    /// One statistic in a save: the definition's permanent id, a resource's current value, and a base value for a statistic whose
    /// definition says "persist base". Only choices are saved: a base value is otherwise a result of the definition, growth and
    /// the build, so it is rebuilt on load and a rebalance reaches old saves.
    /// </summary>
    [Serializable]
    public sealed class StatisticSaveEntry {

        [SerializeField] private string _id;
        [SerializeField] private float _current;
        [SerializeField] private bool _hasBase;
        [SerializeField] private float _base;

        public StatisticSaveEntry() { }

        public StatisticSaveEntry(string id, float current, bool hasBase, float baseValue) {
            _id = id;
            _current = current;
            _hasBase = hasBase;
            _base = baseValue;
        }

        /// <summary>The statistic definition's save id.</summary>
        public string Id => _id;

        /// <summary>A resource's current value; unused for a value statistic.</summary>
        public float Current => _current;

        public bool HasBase => _hasBase;

        public float Base => _base;
    }

    /// <summary>
    /// What <see cref="StatisticState.Capture"/> returns and <see cref="StatisticState.Restore"/> takes: every resource's current
    /// value and the base value of each statistic marked "persist base". It is a plain serializable class (JSON works); the save
    /// service wraps it in the entity's section in Phase 8. It is versioned so a later format can read an older one.
    /// </summary>
    [Serializable]
    public sealed class StatisticSaveData {

        /// <summary>The format this build writes and reads.</summary>
        public const int CurrentVersion = 1;

        [SerializeField] private int _version = CurrentVersion;
        [SerializeField] private List<StatisticSaveEntry> _entries = new List<StatisticSaveEntry>();

        public int Version => _version;

        public IReadOnlyList<StatisticSaveEntry> Entries => _entries;

        public void Add(StatisticSaveEntry entry) {
            if (entry == null) throw new ArgumentNullException(nameof(entry));
            _entries.Add(entry);
        }
    }

    /// <summary>What <see cref="StatisticState.Restore"/> did: how many statistics it set, the saved ones this entity no longer has, and whether the save was too new to read.</summary>
    public sealed class StatisticRestoreReport {

        private readonly List<string> _unknown = new List<string>();

        /// <summary>How many statistics took a saved value.</summary>
        public int Applied { get; internal set; }

        /// <summary>Ids in the save that the entity has no statistic for (the statistic was removed in a rebalance). They are skipped.</summary>
        public IReadOnlyList<string> Unknown => _unknown;

        /// <summary>True if the save's version is newer than this build reads. Nothing was applied.</summary>
        public bool Unsupported { get; internal set; }

        internal void AddUnknown(string id) { _unknown.Add(id); }
    }
}
