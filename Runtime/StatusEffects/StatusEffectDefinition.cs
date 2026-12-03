using System;
using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Support.Validation;
using UnityEngine;

namespace BBUnity.StatusEffects {

    /// <summary>The family of traits a status effect accepts: what the effect <i>is</i> (dispellable, a debuff), not what it does (that is its parts).</summary>
    [ExtensionPoint, Serializable]
    public abstract class StatusEffectTrait : Trait { }

    /// <summary>
    /// A temporary or conditional bundle of changes on an entity: poison, slow, stun, a shield spell, an item's passive. It holds
    /// <see cref="StatusEffectSettings"/> (tags, duration, stacking, what blocks it) and a list of <see cref="StatusEffectPart"/>s that do
    /// the work. The asset is immutable at run time; every application makes an instance (see <see cref="StatusEffectState"/>).
    /// <para>
    /// An effect can name a <b>parent</b> of its own kind (Deadly Poison under Poison). Its parts are then the parent's with its own
    /// applied on top, by stable id: a part with an inherited part's id replaces it, a new part is added, and an inherited part can be
    /// removed. The settings are one layer item: a child inherits its parent's whole, or <b>overrides</b> them whole with its own.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "StatusEffect_", menuName = "BBUnity/StatusEffects/Status Effect Definition")]
    public class StatusEffectDefinition : TraitedDefinition {

        [SerializeField, TextArea] private string _description;
        [SerializeField] private Sprite _icon;

        [SerializeField, Tooltip("With a parent: use these settings instead of the parent's. Off inherits the parent's settings whole.")]
        private bool _overrideSettings = true;
        [SerializeField] private StatusEffectSettings _settings = new StatusEffectSettings();

        [SerializeField] private StatusEffectPartList _parts = new StatusEffectPartList();
        [SerializeField, HideInInspector] private List<ItemId> _removedParts = new List<ItemId>();

        [NonSerialized] private List<StatusEffectPart> _resolvedParts;
        [NonSerialized] private int _resolvedEpoch;

        public override Type TraitFamily => typeof(StatusEffectTrait);

        public string Description => _description;

        public Sprite Icon => _icon;

        /// <summary>The settings this definition has itself (used when it has no parent, or overrides).</summary>
        public StatusEffectSettings OwnSettings => _settings;

        public bool OverridesSettings => _overrideSettings;

        /// <summary>The ids of the inherited parts this definition drops.</summary>
        public IReadOnlyList<ItemId> RemovedParts => _removedParts;

        /// <summary>The parts the definition holds itself, empty slots included.</summary>
        public IReadOnlyList<StatusEffectPart> OwnParts => _parts.Items;

        private StatusEffectDefinition ParentEffect {
            get {
                var parent = Parent as StatusEffectDefinition;
                return parent != null && parent.GetType() == GetType() ? parent : null;
            }
        }

        /// <summary>The settings in force: this definition's own, or, with a parent and no override, the parent's (followed up the chain, cut at the longest allowed).</summary>
        public StatusEffectSettings Settings {
            get {
                var definition = this;
                for (var depth = 0; depth <= LayerResolver.MaxParents; depth++) {
                    var parent = definition.ParentEffect;
                    if (parent == null || definition._overrideSettings) return definition._settings ?? (definition._settings = new StatusEffectSettings());
                    definition = parent;
                }
                return definition._settings ?? (definition._settings = new StatusEffectSettings());
            }
        }

        /// <summary>The parts to run: the parents' with this definition's own applied on top, without empty slots.</summary>
        public IReadOnlyList<StatusEffectPart> Parts {
            get {
                if (_resolvedParts == null || _resolvedEpoch != LayerEpoch) {
                    _resolvedParts = ResolveParts().Items;
                    _resolvedEpoch = LayerEpoch;
                }
                return _resolvedParts;
            }
        }

        private LayerResolution<StatusEffectPart> ResolveParts() {
            return LayerResolver.Resolve(
                this,
                definition => definition.ParentEffect,
                definition => definition._parts.Items,
                definition => definition._removedParts,
                part => part.Id,
                part => part.OverridesInherited);
        }

        // ---- changing parts (editor tools, builders and tests; definitions are immutable at runtime) ----

        public StatusEffectSettings SetSettings(StatusEffectSettings settings) {
            _settings = settings ?? new StatusEffectSettings();
            return _settings;
        }

        /// <summary>Whether a child uses its own settings (true) or inherits its parent's (false). Ignored with no parent.</summary>
        public void SetOverrideSettings(bool overrideSettings) {
            _overrideSettings = overrideSettings;
            InvalidateTraitCache();
        }

        public void AddPart(StatusEffectPart part) {
            if (part == null) throw new ArgumentNullException(nameof(part));
            _parts.Add(part);
            EnsurePartIds();
            InvalidateTraitCache();
        }

        public bool RemovePart(StatusEffectPart part) {
            var removed = _parts.Remove(part);
            InvalidateTraitCache();
            return removed;
        }

        /// <summary>Adds <paramref name="replacement"/> to replace the inherited part <paramref name="inherited"/>: it takes that part's id. The parent is untouched.</summary>
        public void OverridePart(StatusEffectPart inherited, StatusEffectPart replacement) {
            if (inherited == null) throw new ArgumentNullException(nameof(inherited));
            if (replacement == null) throw new ArgumentNullException(nameof(replacement));
            if (!inherited.Id.IsValid) throw new InvalidOperationException("The inherited part has no id yet; reselect its definition.");
            replacement.MarkAsOverride(inherited.Id);
            _parts.Add(replacement);
            EnsurePartIds();
            InvalidateTraitCache();
        }

        /// <summary>Drops an inherited part from this definition (the parent keeps it).</summary>
        public void RemoveInheritedPart(StatusEffectPart inherited) {
            if (inherited == null) throw new ArgumentNullException(nameof(inherited));
            if (!inherited.Id.IsValid) throw new InvalidOperationException("The inherited part has no id yet; reselect its definition.");
            if (!_removedParts.Contains(inherited.Id)) _removedParts.Add(inherited.Id);
            InvalidateTraitCache();
        }

        /// <summary>Gives every part without an id one, and a copy that shares another's a new one. Returns true if anything changed.</summary>
        public bool EnsurePartIds() {
            return ItemIds.Repair(ItemIds.Flatten(_parts.Items));
        }

        // ---- validation ----

        public override void Validate(List<ValidationIssue> issues) {
            base.Validate(issues);

            for (var i = 0; i < _parts.Count; i++) {
                if (_parts.Items[i] == null) issues.Add(ValidationIssue.Error("Part " + (i + 1) + " of '" + name + "' is missing: its class no longer exists.", this));
            }
            foreach (var part in Parts) {
                ItemValidator.Validate(part, this, issues);
            }

            var settings = Settings;
            if (settings.Stacking == StatusStacking.Intensity && settings.MaxStacks < 2) {
                issues.Add(ValidationIssue.Warning("'" + name + "' stacks by intensity but its maximum is 1, so it never stacks.", this));
            }
            if (!settings.BlockedBy.IsEmpty && ContainsAnyEffectTag(settings)) {
                issues.Add(ValidationIssue.Warning("'" + name + "' is blocked by a tag query that its own effect tags match, so it could block itself on re-apply.", this));
            }

            foreach (var problem in ResolveParts().Problems) {
                var owner = ((UnityEngine.Object)problem.Owner).name;
                switch (problem.Kind) {
                    case LayerProblemKind.OverrideHasNothingToReplace:
                        issues.Add(ValidationIssue.Warning("A part override in '" + owner + "' has nothing to replace: its parent no longer has that part. It is added as a new part.", this));
                        break;
                    case LayerProblemKind.RemovedItemMissing:
                        issues.Add(ValidationIssue.Warning("'" + owner + "' removes an inherited part its parent no longer has.", this));
                        break;
                    case LayerProblemKind.DuplicateKey:
                        issues.Add(ValidationIssue.Error("Two parts of '" + owner + "' share an id. Only the first is used; reselect the definition to repair it.", this));
                        break;
                    case LayerProblemKind.RemovedAndListed:
                        issues.Add(ValidationIssue.Warning("'" + owner + "' both removes and lists the same part. The listed one is kept.", this));
                        break;
                }
            }
        }

        private static bool ContainsAnyEffectTag(StatusEffectSettings settings) {
            return !settings.EffectTags.IsEmpty && settings.BlockedBy.Matches(settings.EffectTags.Tags);
        }

#if UNITY_EDITOR
        protected override void OnValidate() {
            base.OnValidate();
            EnsurePartIds();
            InvalidateTraitCache();
        }
#endif
    }
}
