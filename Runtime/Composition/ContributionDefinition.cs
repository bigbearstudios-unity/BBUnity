using System.Collections.Generic;
using BBUnity.Identity;
using BBUnity.Support.Validation;
using UnityEngine;

namespace BBUnity.Composition {

    /// <summary>
    /// The base of a contribution asset. A subclass for one kind of target (for example one for loot tables) is
    /// <see cref="ContributionDefinition{TEntry}"/> with the entry type filled in; it has an id like any definition, so a pack's
    /// contribution has a pack-prefixed one.
    /// </summary>
    public abstract class ContributionDefinition : ScriptableObject, IIdentified, IValidatable {

        [SerializeField] private UniqueId _uniqueId;
        [SerializeField, Tooltip("The id of the definition this adds to.")] private string _targetKey;
        [SerializeField, Tooltip("Lower orders are merged first when several contributions add to one target.")] private int _order;
        [SerializeField] private ConflictPolicy _policy = ConflictPolicy.Append;

        public UniqueId Id => _uniqueId;

        /// <summary>The target's id, from the text typed in the inspector.</summary>
        public UniqueId TargetId => UniqueId.Parse(_targetKey);

        public int Order => _order;

        public ConflictPolicy Policy => _policy;

        /// <summary>The pack in this contribution's readable id (<c>shadowcrypt.more_loot</c>), or the base game.</summary>
        public string Source => _uniqueId.Pack ?? DefinitionRegistry.BaseSource;

        public virtual void Validate(List<ValidationIssue> issues) {
            if (!_uniqueId.IsValid) issues.Add(ValidationIssue.Error("'" + name + "' has no id.", this));
            if (!TargetId.IsValid) issues.Add(ValidationIssue.Error("'" + name + "' does not name a target.", this));
            if (_uniqueId.IsValid && !_uniqueId.IsValidForPack(Source)) issues.Add(ValidationIssue.Error("The id of '" + name + "' needs the pack prefix.", this));
        }

#if UNITY_EDITOR
        protected virtual void Reset() {
            EnsureId();
        }

        protected virtual void OnValidate() {
            EnsureId();
        }

        private void EnsureId() {
            if (_uniqueId.IsValid) return;
            _uniqueId = UniqueId.New();
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }

    /// <summary>A contribution whose entries are of one type, the entry type of the target it adds to.</summary>
    public abstract class ContributionDefinition<TEntry> : ContributionDefinition, IContribution<TEntry> {

        [SerializeField] private List<TEntry> _entries = new List<TEntry>();

        public IReadOnlyList<TEntry> Entries => _entries;
    }
}
