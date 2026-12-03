using System;
using System.Collections.Generic;
using BBUnity.Entities;
using UnityEngine;

namespace BBUnity.Combat.Targeting {

    /// <summary>What a mode remembers between searches: the held target, and what the player has asked for since.</summary>
    public sealed class TargetingState {

        /// <summary>The target held now (a reference, never the model).</summary>
        public EntityRef Held { get; set; }

        /// <summary>+1 or -1 for a cycle asked for and not yet acted on.</summary>
        public int CycleRequest { get; set; }

        /// <summary>The player let go; nothing is picked up automatically until they cycle again.</summary>
        public bool Released { get; set; }

        /// <summary>A let-go asked for and not yet acted on.</summary>
        public bool ReleaseRequest { get; set; }
    }

    /// <summary>
    /// How an entity's aim and target come from its candidates: no target at all, an aim bent toward the best one, the best one picked for it, or
    /// one held until broken. A mode picks from the candidates a search found; the selector says which is best. A new way is a new class.
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class TargetingMode {

        /// <summary>A held target is kept up to this far; 0 for no more than the acquire range. The search reaches this far.</summary>
        public virtual float BreakRange => 0f;

        /// <summary>False for a mode that never looks at candidates, so no search is made.</summary>
        public virtual bool UsesCandidates => true;

        /// <summary>The index of the candidate to target, or -1 for none. <paramref name="heldIndex"/> is where the held target sits in the list, or -1.</summary>
        public abstract int Resolve(TargetingState state, TargetingContext context, IReadOnlyList<TargetCandidate> candidates, TargetSelector selector, int heldIndex);

        /// <summary>The direction to fire in, given the target (if any) and where it is.</summary>
        public virtual Vector2 ShapeAim(TargetingContext context, bool hasTarget, Vector2 targetPoint) {
            return context.Aim;
        }

        /// <summary>The unit vector from the seeker toward a point, or the aim when the point is on top of it.</summary>
        protected static Vector2 Toward(TargetingContext context, Vector2 point) {
            var along = point - context.Origin;
            return along.sqrMagnitude < 1e-8f ? context.Aim : along.normalized;
        }
    }

    /// <summary>The aim as it comes (from the input or the facing). No target. The default.</summary>
    [Serializable]
    public sealed class AimOnly : TargetingMode {

        public override bool UsesCandidates => false;

        public override int Resolve(TargetingState state, TargetingContext context, IReadOnlyList<TargetCandidate> candidates, TargetSelector selector, int heldIndex) {
            return -1;
        }
    }

    /// <summary>
    /// The aim bent toward the best candidate inside a cone. The strength is how much of the way to the candidate it bends (an accessibility
    /// option scales it), the maximum bounds how far, and the stickiness keeps the last candidate while it stays a little outside the cone.
    /// </summary>
    [Serializable]
    public sealed class AimAssist : TargetingMode {

        [SerializeField, Range(1f, 90f), Tooltip("Half the width of the cone that candidates are picked from, in degrees.")] private float _coneDegrees = 25f;
        [SerializeField, Range(0f, 1f), Tooltip("How much of the angle to the candidate it bends the aim by.")] private float _strength = 0.6f;
        [SerializeField, Range(0f, 90f), Tooltip("The most it ever bends the aim, in degrees.")] private float _maximumBendDegrees = 12f;
        [SerializeField, Range(0f, 45f), Tooltip("A candidate already assisted is kept while it is within the cone plus this many degrees.")] private float _stickinessDegrees = 10f;

        public AimAssist() { }

        public AimAssist(float coneDegrees, float strength, float maximumBendDegrees, float stickinessDegrees = 0f) {
            _coneDegrees = coneDegrees;
            _strength = strength;
            _maximumBendDegrees = maximumBendDegrees;
            _stickinessDegrees = stickinessDegrees;
        }

        public float ConeDegrees => _coneDegrees;
        public float Strength => _strength;
        public float MaximumBendDegrees => _maximumBendDegrees;
        public float StickinessDegrees => _stickinessDegrees;

        public override int Resolve(TargetingState state, TargetingContext context, IReadOnlyList<TargetCandidate> candidates, TargetSelector selector, int heldIndex) {
            if (heldIndex >= 0 && candidates[heldIndex].Angle <= _coneDegrees + _stickinessDegrees && candidates[heldIndex].Distance <= context.AcquireRange) return heldIndex;
            return selector.Choose(context, candidates, _coneDegrees);
        }

        public override Vector2 ShapeAim(TargetingContext context, bool hasTarget, Vector2 targetPoint) {
            if (!hasTarget) return context.Aim;
            var wanted = Vector2.SignedAngle(context.Aim, Toward(context, targetPoint));
            var bend = Mathf.Clamp(wanted * _strength * Mathf.Clamp01(context.AssistScale), -_maximumBendDegrees, _maximumBendDegrees);
            return (Quaternion.Euler(0f, 0f, bend) * context.Aim).normalized;
        }
    }

    /// <summary>The best candidate by the selector, no input (a turret, an enemy, a homing spell). The aim points at it.</summary>
    [Serializable]
    public sealed class Automatic : TargetingMode {

        [SerializeField, Tooltip("Keeps the current target while it remains a candidate, instead of switching to whatever is best now.")] private bool _keepWhileValid = true;

        public Automatic() { }

        public Automatic(bool keepWhileValid) { _keepWhileValid = keepWhileValid; }

        public bool KeepWhileValid => _keepWhileValid;

        public override int Resolve(TargetingState state, TargetingContext context, IReadOnlyList<TargetCandidate> candidates, TargetSelector selector, int heldIndex) {
            if (_keepWhileValid && heldIndex >= 0) return heldIndex;
            return selector.Choose(context, candidates);
        }

        public override Vector2 ShapeAim(TargetingContext context, bool hasTarget, Vector2 targetPoint) {
            return hasTarget ? Toward(context, targetPoint) : context.Aim;
        }
    }

    /// <summary>
    /// A chosen target held until broken. The player cycles with the target intents; the lock breaks when the target dies, goes beyond the break
    /// distance, is hidden behind cover (when the filter asks for a view) or the player lets go. The aim points at the target.
    /// </summary>
    [Serializable]
    public sealed class LockOn : TargetingMode {

        [SerializeField, Min(0f), Tooltip("The lock holds up to this far, in units: further than new targets are picked from, so it does not flicker at the edge.")] private float _breakDistance = 16f;
        [SerializeField, Tooltip("Locks onto the selector's best candidate without being asked. Off waits for the player to cycle.")] private bool _autoAcquire;

        public LockOn() { }

        public LockOn(float breakDistance, bool autoAcquire = false) {
            _breakDistance = breakDistance;
            _autoAcquire = autoAcquire;
        }

        public override float BreakRange => _breakDistance;

        public bool AutoAcquire => _autoAcquire;

        public override int Resolve(TargetingState state, TargetingContext context, IReadOnlyList<TargetCandidate> candidates, TargetSelector selector, int heldIndex) {
            if (state.CycleRequest != 0) {
                var next = Cycle(context, candidates, heldIndex, state.CycleRequest);
                state.CycleRequest = 0;
                if (next >= 0) {
                    state.Released = false;
                    return next;
                }
                return heldIndex;
            }
            if (heldIndex >= 0) return heldIndex;
            return _autoAcquire && !state.Released ? selector.Choose(context, candidates) : -1;
        }

        public override Vector2 ShapeAim(TargetingContext context, bool hasTarget, Vector2 targetPoint) {
            return hasTarget ? Toward(context, targetPoint) : context.Aim;
        }

        // The candidates are nearest first, so cycling steps outward and wraps. Only those new targets could be picked from count.
        private static int Cycle(TargetingContext context, IReadOnlyList<TargetCandidate> candidates, int heldIndex, int direction) {
            var count = candidates.Count;
            if (count == 0) return -1;
            var start = heldIndex >= 0 ? heldIndex : (direction > 0 ? -1 : count);
            for (var step = 1; step <= count; step++) {
                var index = ((start + direction * step) % count + count) % count;
                if (candidates[index].Distance <= context.AcquireRange && index != heldIndex) return index;
            }
            return -1;
        }
    }
}
