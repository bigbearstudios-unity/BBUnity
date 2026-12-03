using System.Collections.Generic;
using BBUnity.Entities;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Combat.Targeting {

    /// <summary>What the last <see cref="TargetingResolver.Update"/> did to the held target.</summary>
    public enum TargetingChange {
        None,
        Acquired,
        Changed,
        Lost
    }

    /// <summary>
    /// The targeting rules as plain logic: given a context and the candidates a search found, it asks the mode who to hold, tracks the held target
    /// and says what changed and why a target was lost. It touches no scene, so each mode and selector is tested on lists.
    /// </summary>
    public sealed class TargetingResolver {

        private readonly TargetingState _state = new TargetingState();
        private TargetingDefinition _definition;
        private EntityModel _heldModel;

        public TargetingResolver(TargetingDefinition definition) {
            _definition = definition;
        }

        public TargetingDefinition Definition {
            get { return _definition; }
            set {
                if (_definition == value) return;
                _definition = value;
                _state.Held = default;
                _heldModel = null;
                _state.CycleRequest = 0;
                Current = default;
            }
        }

        public TargetingState State => _state;

        /// <summary>The target and the aim as of the last update.</summary>
        public CombatTarget Current { get; private set; }

        public TargetingChange Change { get; private set; }

        /// <summary>The target held before the last change.</summary>
        public EntityRef Previous { get; private set; }

        public TargetLostReason LostReason { get; private set; }

        public void RequestCycle(int direction) { _state.CycleRequest = direction > 0 ? 1 : -1; }

        public void RequestRelease() { _state.ReleaseRequest = true; }

        /// <summary>Runs the mode over the candidates. <paramref name="blocked"/> lists those cover hid (to tell a lost view from a filter), or is null.</summary>
        public CombatTarget Update(TargetingContext context, IReadOnlyList<TargetCandidate> candidates, IdentityRegistry identities, IReadOnlyCollection<EntityModel> blocked = null) {
            Change = TargetingChange.None;
            if (_definition == null) return Current = CombatTarget.AimedAt(context.Aim);

            var mode = _definition.Mode;
            var held = _state.Held;
            EntityModel heldModel = null;
            var hasHeld = !held.IsNull && held.TryGet(identities, out heldModel);

            if (_state.ReleaseRequest) {
                _state.ReleaseRequest = false;
                _state.CycleRequest = 0;
                _state.Released = true;
                if (!held.IsNull) return Lose(context, held, TargetLostReason.Released);
            }

            var heldIndex = -1;
            if (hasHeld) {
                for (var i = 0; i < candidates.Count; i++) if (candidates[i].Model == heldModel) { heldIndex = i; break; }
            }
            if (!held.IsNull && heldIndex < 0) {
                _state.CycleRequest = 0;
                return Lose(context, held, WhyAbsent(context, mode, heldModel, hasHeld, blocked));
            }

            var chosen = mode.Resolve(_state, context, candidates, _definition.Selector, heldIndex);
            if (chosen < 0) {
                Current = CombatTarget.AimedAt(mode.ShapeAim(context, false, default));
                if (!held.IsNull) return Lose(context, held, TargetLostReason.Filtered);
                return Current;
            }

            var candidate = candidates[chosen];
            var next = new EntityRef(candidate.Model);
            if (held.IsNull) {
                Change = TargetingChange.Acquired;
            } else if (held != next) {
                Change = TargetingChange.Changed;
                Previous = held;
            }
            _state.Held = next;
            _heldModel = candidate.Model;
            _state.Released = false;
            return Current = CombatTarget.OnEntity(candidate.Model, candidate.Position, mode.ShapeAim(context, true, candidate.Position));
        }

        private CombatTarget Lose(TargetingContext context, EntityRef held, TargetLostReason reason) {
            Change = TargetingChange.Lost;
            Previous = held;
            LostReason = reason;
            _state.Held = default;
            _heldModel = null;
            return Current = CombatTarget.AimedAt(_definition.Mode.ShapeAim(context, false, default));
        }

        private TargetLostReason WhyAbsent(TargetingContext context, TargetingMode mode, EntityModel model, bool resolved, IReadOnlyCollection<EntityModel> blocked) {
            if (!resolved || model == null) model = _heldModel;
            if (model == null) return TargetLostReason.Gone;
            if (!model.IsAlive) return TargetLostReason.Died;
            if (model.View == null) return TargetLostReason.Gone;

            var reach = Mathf.Max(_definition.Filter.Range, mode.BreakRange);
            if (Vector2.Distance(context.Origin, model.View.transform.position) > reach) return TargetLostReason.OutOfRange;
            if (blocked != null) foreach (var each in blocked) if (each == model) return TargetLostReason.LineOfSight;
            return TargetLostReason.Filtered;
        }
    }
}
