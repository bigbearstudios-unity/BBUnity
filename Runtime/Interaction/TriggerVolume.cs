using System;
using System.Collections.Generic;
using BBUnity.Combat;
using UnityEngine;

namespace BBUnity.Interaction {

    /// <summary>
    /// The neutral part of a trigger volume: it keeps who is inside, applies the filter, counts an object once however many of
    /// its colliders touch the volume, and raises <see cref="Entered"/> and <see cref="Exited"/> (and the same on the game
    /// bus) once each. A dimension's component (<c>TriggerVolume2D</c>) says what the shape is and calls
    /// <see cref="ReportEnter"/> and <see cref="ReportExit"/> from its physics callbacks.
    /// </summary>
    public abstract class TriggerVolume : MonoBehaviour, ITriggerVolume {

        [SerializeField, Tooltip("The layers whose objects count.")]
        private LayerMask _layers = ~0;

        [SerializeField, Tooltip("When the volume counts as set off.")]
        private TriggerMode _mode = TriggerMode.Enter;

        [SerializeField, Min(1), Tooltip("For Count mode: how many objects must be inside.")]
        private int _requiredCount = 1;

        // How many of an occupant's colliders are inside, so an object with two colliders enters and leaves once.
        private readonly Dictionary<GameObject, int> _colliderCounts = new Dictionary<GameObject, int>();
        private readonly List<GameObject> _occupants = new List<GameObject>();

        public event Action<ITriggerVolume, GameObject> Entered;

        public event Action<ITriggerVolume, GameObject> Exited;

        public abstract SpatialShape Shape { get; }

        public TriggerMode Mode => _mode;

        public int RequiredCount => _requiredCount;

        public IReadOnlyList<GameObject> Occupants {
            get {
                DropDestroyed();
                return _occupants;
            }
        }

        public bool IsOccupied => Occupants.Count > 0;

        public bool IsActive {
            get {
                switch (_mode) {
                    case TriggerMode.Occupied: return IsOccupied;
                    case TriggerMode.Count: return Occupants.Count >= _requiredCount;
                    default: return false;
                }
            }
        }

        /// <summary>Whether an object counts. Override to add a tag or faction rule; call the base to keep the layer check.</summary>
        public virtual bool Accepts(GameObject candidate) {
            return candidate != null && (_layers.value & (1 << candidate.layer)) != 0;
        }

        /// <summary>Something touched the volume. Ignored if the filter refuses it; the first touch of an object is its entry.</summary>
        protected void ReportEnter(GameObject occupant) {
            if (!Accepts(occupant)) { return; }

            _colliderCounts.TryGetValue(occupant, out int touching);
            _colliderCounts[occupant] = touching + 1;
            if (touching > 0) { return; }

            _occupants.Add(occupant);
            Entered?.Invoke(this, occupant);
            if (Game.HasRoot) { Game.Events.Publish(new TriggerEntered(this, occupant)); }
        }

        /// <summary>Something stopped touching the volume; the last touch of an object is its exit.</summary>
        protected void ReportExit(GameObject occupant) {
            if (occupant == null || !_colliderCounts.TryGetValue(occupant, out int touching)) { return; }

            if (touching > 1) {
                _colliderCounts[occupant] = touching - 1;
                return;
            }

            Remove(occupant);
        }

        protected virtual void OnDisable() {
            // Physics sends no exit for a collider that was disabled, so everything inside leaves now.
            foreach (GameObject occupant in _occupants.ToArray()) { Remove(occupant); }
        }

        private void DropDestroyed() {
            for (int i = _occupants.Count - 1; i >= 0; i--) {
                if (_occupants[i] == null) {
                    // A destroyed object compares equal to null but is still the dictionary key; no exit can name it.
                    _occupants.RemoveAt(i);
                }
            }

            if (_colliderCounts.Count == _occupants.Count) { return; }

            var stale = new List<GameObject>();
            foreach (GameObject key in _colliderCounts.Keys) { if (key == null) { stale.Add(key); } }
            foreach (GameObject key in stale) { _colliderCounts.Remove(key); }
        }

        private void Remove(GameObject occupant) {
            _colliderCounts.Remove(occupant);
            _occupants.Remove(occupant);
            Exited?.Invoke(this, occupant);
            if (Game.HasRoot) { Game.Events.Publish(new TriggerExited(this, occupant)); }
        }
    }
}
