using System;
using System.Collections.Generic;
using BBUnity.Identity;
using BBUnity.Localization;
using BBUnity.Support.Validation;
using UnityEngine;

namespace BBUnity.Composition {

    /// <summary>
    /// The base of every composable definition: a bare definition (an id and a name) that gains abilities from
    /// <see cref="Trait"/>s. Item, entity, statistic and action definitions derive from it. A definition with no traits is valid
    /// and does nothing.
    /// <para>
    /// Systems ask "can this do X?" with <see cref="Get{T}"/> and <see cref="Has{T}"/> over the interfaces and classes of the
    /// traits. The answers are cached, so nothing scans at runtime. A definition reports what is wrong with itself through
    /// <see cref="Validate"/>.
    /// </para>
    /// <para>
    /// A definition can name a <b>parent</b> of its own kind (<see cref="Parent"/>). Its traits are then the parent's with its own
    /// applied on top (<see cref="LayerResolver"/>): a trait of its own with the id of an inherited one replaces it
    /// (<see cref="OverrideTrait"/>), a new trait is added, and <see cref="RemoveInheritedTrait"/> drops one.
    /// </para>
    /// <para>Tags join the base when the tag system arrives (Todos Phase 3).</para>
    /// </summary>
    public abstract class TraitedDefinition : NamedDefinition, IValidatable, ISerializationCallbackReceiver {

        [SerializeField, Tooltip("A definition of the same kind to inherit from. Its traits apply first; this definition adds to them, replaces them or removes them.")]
        private TraitedDefinition _parent;
        [SerializeField] private TraitList _traits = new TraitList();
        [SerializeField, HideInInspector] private List<ItemId> _removedTraits = new List<ItemId>();

        // Every definition's cache is dropped when any one changes, so a child never serves a stale answer about its parent.
        // Nothing changes while the game runs, so this costs nothing there.
        private static int s_epoch;

        /// <summary>Changes whenever any definition's traits or parents change. A subclass that caches something resolved through its parents drops it when this moves.</summary>
        protected static int LayerEpoch => s_epoch;

        [NonSerialized] private List<Trait> _effective;
        [NonSerialized] private Dictionary<Type, Trait> _byType;
        [NonSerialized] private int _cachedEpoch;

        /// <summary>The family of traits this kind of definition accepts. A trait outside it needs <c>[TraitFor]</c> or <c>[TraitForAll]</c>.</summary>
        public virtual Type TraitFamily => typeof(Trait);

        /// <summary>The traits the definition holds itself, empty slots included.</summary>
        public IReadOnlyList<Trait> OwnTraits => _traits.Items;

        /// <summary>The definition this one inherits from, or null.</summary>
        public TraitedDefinition Parent => _parent;

        /// <summary>The ids of the inherited traits this definition drops.</summary>
        public IReadOnlyList<ItemId> RemovedTraits => _removedTraits;

        /// <summary>
        /// The definition's traits: its parents' with its own applied on top, without the empty slots left by a class that no longer exists.
        /// </summary>
        public IReadOnlyList<Trait> Traits {
            get {
                EnsureCache();
                return _effective;
            }
        }

        // ---- lookup ----

        /// <summary>The first trait that is a <typeparamref name="T"/> (a trait class or a contract interface), or null.</summary>
        public T Get<T>() where T : class {
            EnsureCache();
            Trait found;
            if (_byType.TryGetValue(typeof(T), out found)) return found as T;
            foreach (var trait in _effective) {
                if (trait is T) {
                    found = trait;
                    break;
                }
            }
            _byType[typeof(T)] = found;
            return found as T;
        }

        public bool Has<T>() where T : class {
            return Get<T>() != null;
        }

        /// <summary>Every trait that is a <typeparamref name="T"/>, in order.</summary>
        public List<T> GetAll<T>() where T : class {
            var result = new List<T>();
            foreach (var trait in Traits) {
                var match = trait as T;
                if (match != null) result.Add(match);
            }
            return result;
        }

        /// <summary>Whether the trait class may be added to this kind of definition.</summary>
        public bool Accepts(Type traitType) {
            if (traitType == null || traitType.IsAbstract || !typeof(Trait).IsAssignableFrom(traitType)) return false;
            if (Attribute.IsDefined(traitType, typeof(TraitForAllAttribute), false)) return true;
            var traitFor = (TraitForAttribute)Attribute.GetCustomAttribute(traitType, typeof(TraitForAttribute), false);
            if (traitFor != null) {
                foreach (var kind in traitFor.DefinitionTypes) {
                    if (kind != null && kind.IsAssignableFrom(GetType())) return true;
                }
            }
            return TraitFamily.IsAssignableFrom(traitType);
        }

        // ---- changing traits (editor tools, builders and tests; definitions are immutable at runtime) ----

        public void AddTrait(Trait trait) {
            _traits.Add(trait);
            InvalidateTraitCache();
        }

        public bool RemoveTrait(Trait trait) {
            var removed = _traits.Remove(trait);
            InvalidateTraitCache();
            return removed;
        }

        /// <summary>Names the definition to inherit from. It must be of the same kind (the same class), or <see cref="Validate"/> reports it and it is ignored.</summary>
        public void SetParent(TraitedDefinition parent) {
            _parent = parent;
            InvalidateTraitCache();
        }

        /// <summary>
        /// Adds <paramref name="replacement"/> to replace the inherited trait <paramref name="inherited"/>: it takes that trait's
        /// id and is flagged as an override. The inherited trait is untouched, so the parent and its other children are not changed.
        /// </summary>
        public void OverrideTrait(Trait inherited, Trait replacement) {
            if (inherited == null) throw new ArgumentNullException(nameof(inherited));
            if (replacement == null) throw new ArgumentNullException(nameof(replacement));
            if (!inherited.Id.IsValid) throw new InvalidOperationException("The inherited trait has no id yet; run the layering migration or EnsureItemIds on its definition.");
            replacement.MarkAsOverride(inherited.Id);
            _traits.Add(replacement);
            InvalidateTraitCache();
        }

        /// <summary>Drops an inherited trait from this definition (the parent keeps it).</summary>
        public void RemoveInheritedTrait(Trait inherited) {
            if (inherited == null) throw new ArgumentNullException(nameof(inherited));
            if (!inherited.Id.IsValid) throw new InvalidOperationException("The inherited trait has no id yet; run the layering migration or EnsureItemIds on its definition.");
            if (!_removedTraits.Contains(inherited.Id)) _removedTraits.Add(inherited.Id);
            InvalidateTraitCache();
        }

        /// <summary>Takes back an inherited trait dropped with <see cref="RemoveInheritedTrait"/>.</summary>
        public void RestoreInheritedTrait(Trait inherited) {
            if (inherited == null) throw new ArgumentNullException(nameof(inherited));
            if (_removedTraits.Remove(inherited.Id)) InvalidateTraitCache();
        }

        /// <summary>
        /// Gives every trait without an id one, and a new id to a copy that shares another trait's. Returns true if anything
        /// changed, so a caller knows to save the asset. The editor does this on every edit and the layering migration does it
        /// for existing assets.
        /// </summary>
        public bool EnsureItemIds() {
            var changed = _traits.EnsureIds();
            if (changed) InvalidateTraitCache();
            return changed;
        }

        /// <summary>How many of the definition's own traits and nested items have no id or share one: what <see cref="EnsureItemIds"/> would change.</summary>
        public int CountItemsNeedingIds() {
            return _traits.CountNeedingIds();
        }

        /// <summary>Drops the cached lookups. Call after changing traits by any route other than the methods above.</summary>
        public void InvalidateTraitCache() {
            _effective = null;
            _byType = null;
            s_epoch++;
        }

        private void EnsureCache() {
            if (_effective == null || _cachedEpoch != s_epoch) BuildCache();
        }

        private void BuildCache() {
            _effective = ResolveLayers().Items;
            _byType = new Dictionary<Type, Trait>();
            _cachedEpoch = s_epoch;
        }

        private LayerResolution<Trait> ResolveLayers() {
            return LayerResolver.Resolve(
                this,
                definition => definition._parent != null && definition._parent.GetType() == definition.GetType() ? definition._parent : null,
                definition => definition._traits.Items,
                definition => definition._removedTraits,
                trait => trait.Id,
                trait => trait.OverridesInherited);
        }

        void ISerializationCallbackReceiver.OnBeforeSerialize() { }

        void ISerializationCallbackReceiver.OnAfterDeserialize() {
            InvalidateTraitCache();
        }

        // ---- validation ----

        /// <summary>
        /// Reports a missing trait class, a trait class written wrongly (see <see cref="ItemValidator"/>), a trait this kind does not accept, conflicts and missing requirements, two traits
        /// that provide one contract, and a trait's own rules.
        /// </summary>
        public virtual void Validate(List<ValidationIssue> issues) {
            var traits = Traits;
            var context = new TraitValidationContext(this, traits);

            for (var i = 0; i < _traits.Count; i++) {
                if (_traits.Items[i] == null) issues.Add(ValidationIssue.Error("Trait " + (i + 1) + " of '" + name + "' is missing: its class no longer exists.", this));
            }

            foreach (var trait in traits) {
                var type = trait.GetType();
                if (!Accepts(type)) issues.Add(ValidationIssue.Error("'" + type.Name + "' cannot be used on " + GetType().Name + " ('" + name + "').", this));

                foreach (ConflictsWithTraitAttribute conflict in type.GetCustomAttributes(typeof(ConflictsWithTraitAttribute), false)) {
                    foreach (var other in traits) {
                        if (!ReferenceEquals(other, trait) && conflict.TraitType.IsInstanceOfType(other)) {
                            issues.Add(ValidationIssue.Error("'" + type.Name + "' conflicts with '" + other.GetType().Name + "' on '" + name + "'.", this));
                        }
                    }
                }

                foreach (RequiresTraitAttribute requirement in type.GetCustomAttributes(typeof(RequiresTraitAttribute), false)) {
                    var found = false;
                    foreach (var other in traits) {
                        if (requirement.TraitType.IsInstanceOfType(other)) { found = true; break; }
                    }
                    if (!found) issues.Add(ValidationIssue.Error("'" + type.Name + "' needs '" + requirement.TraitType.Name + "' on '" + name + "'.", this));
                }

                // The shape mistakes an author can make by writing a trait class (no [Serializable], no parameterless constructor, a saved dictionary).
                ItemValidator.Validate(trait, this, issues);

                var validator = trait as ITraitValidator;
                if (validator != null) validator.Validate(context, issues);
            }

            ValidateContracts(traits, issues);
            ValidateLayers(issues);
        }

        private void ValidateLayers(List<ValidationIssue> issues) {
            if (_parent != null && _parent.GetType() != GetType()) {
                issues.Add(ValidationIssue.Error("The parent '" + _parent.name + "' of '" + name + "' is a " + _parent.GetType().Name + ", not a " + GetType().Name + ". The parent is ignored.", this));
            }
            foreach (var problem in ResolveLayers().Problems) {
                var owner = ((UnityEngine.Object)problem.Owner).name;
                switch (problem.Kind) {
                    case LayerProblemKind.Cycle:
                        issues.Add(ValidationIssue.Error("The parents of '" + name + "' form a cycle. The chain is cut where it repeats.", this));
                        break;
                    case LayerProblemKind.TooDeep:
                        issues.Add(ValidationIssue.Error("'" + name + "' has more than " + LayerResolver.MaxParents + " parents. Only the nearest " + LayerResolver.MaxParents + " apply.", this));
                        break;
                    case LayerProblemKind.OverrideHasNothingToReplace:
                        issues.Add(ValidationIssue.Warning("An override in '" + owner + "' has nothing to replace: its parent no longer has that trait. It is added as a new trait.", this));
                        break;
                    case LayerProblemKind.RemovedItemMissing:
                        issues.Add(ValidationIssue.Warning("'" + owner + "' removes an inherited trait its parent no longer has.", this));
                        break;
                    case LayerProblemKind.DuplicateKey:
                        issues.Add(ValidationIssue.Error("Two traits of '" + owner + "' share an id. Only the first is used; reselect the definition to repair it.", this));
                        break;
                    case LayerProblemKind.RemovedAndListed:
                        issues.Add(ValidationIssue.Warning("'" + owner + "' both removes and lists the same trait. The listed one is kept.", this));
                        break;
                }
            }
        }

        private void ValidateContracts(IReadOnlyList<Trait> traits, List<ValidationIssue> issues) {
            var providers = new Dictionary<Type, Trait>();
            foreach (var trait in traits) {
                foreach (var contract in trait.GetType().GetInterfaces()) {
                    if (!contract.IsDefined(typeof(TraitContractAttribute), false)) continue;
                    Trait first;
                    if (providers.TryGetValue(contract, out first)) {
                        issues.Add(ValidationIssue.Error("'" + first.GetType().Name + "' and '" + trait.GetType().Name + "' both provide " + contract.Name + " on '" + name + "'. Only one trait may.", this));
                    } else {
                        providers.Add(contract, trait);
                    }
                }
            }
        }

#if UNITY_EDITOR
        protected override void OnValidate() {
            base.OnValidate();
            // Repairs a new trait's missing id and a duplicated trait's shared one (the editor adds and copies traits by field).
            EnsureItemIds();
            InvalidateTraitCache();
        }
#endif
    }
}
