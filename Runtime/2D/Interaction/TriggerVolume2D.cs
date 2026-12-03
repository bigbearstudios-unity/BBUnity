using BBUnity.Combat;
using UnityEngine;

namespace BBUnity.Interaction {

    /// <summary>
    /// A <see cref="TriggerVolume"/> over a 2D trigger collider: the shape is the collider's bounds, and Unity's trigger
    /// callbacks feed the neutral occupancy logic. An object counts as its rigidbody's object when it has one, so an entity with
    /// several child colliders is one occupant.
    /// </summary>
    [AddComponentMenu("BBUnity/Interaction/Trigger Volume 2D")]
    [RequireComponent(typeof(Collider2D))]
    public class TriggerVolume2D : TriggerVolume {

        private Collider2D _collider;

        public override SpatialShape Shape {
            get {
                Bounds bounds = Collider.bounds;
                return SpatialShape.Box(bounds.center, bounds.size);
            }
        }

        private Collider2D Collider {
            get {
                if (_collider == null) { _collider = GetComponent<Collider2D>(); }
                return _collider;
            }
        }

        private void Reset() {
            Collider.isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other) {
            ReportEnter(OccupantOf(other));
        }

        private void OnTriggerExit2D(Collider2D other) {
            ReportExit(OccupantOf(other));
        }

        private static GameObject OccupantOf(Collider2D other) {
            return other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject;
        }
    }
}
