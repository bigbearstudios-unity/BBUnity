using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>One thing a spatial query found. A small struct, so a query writes into a caller's array and allocates nothing.</summary>
    public readonly struct SpatialHit {

        public SpatialHit(GameObject receiver, Vector3 point, float distance) : this(receiver, point, distance, Vector3.zero) { }

        public SpatialHit(GameObject receiver, Vector3 point, float distance, Vector3 normal) {
            Receiver = receiver;
            Point = point;
            Distance = distance;
            Normal = normal;
        }

        /// <summary>The object that was found (a data-only entity has no object and is never found by geometry).</summary>
        public GameObject Receiver { get; }

        /// <summary>The point on the receiver closest to where the query was centered.</summary>
        public Vector3 Point { get; }

        /// <summary>From the query's center (or point) to <see cref="Point"/>.</summary>
        public float Distance { get; }

        /// <summary>The surface normal at the contact, pointing out of what was hit. Zero when the query does not know it (an overlap).</summary>
        public Vector3 Normal { get; }
    }
}
