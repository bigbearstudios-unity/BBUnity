using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>
    /// Asking the world what is where, without knowing whether it is 2D or 3D, so ranges, line of sight, targeting and
    /// delivery logic stay neutral. Reached as <c>Game.Session.Spatial</c>. The 2D implementation is
    /// <c>SpatialQuery2D</c>; tests use a stub that answers from a list. Results are written into the caller's buffer, so a
    /// query allocates nothing.
    /// </summary>
    public interface ISpatialQuery {

        /// <summary>
        /// Writes what overlaps the shape into <paramref name="results"/> (not sorted) and returns how many it wrote, at most
        /// the buffer's length.
        /// </summary>
        int Overlap(in SpatialShape shape, in QueryFilter filter, SpatialHit[] results);

        /// <summary>The closest thing within <paramref name="maxDistance"/> of the point, or false if there is none.</summary>
        bool Nearest(Vector3 point, float maxDistance, in QueryFilter filter, out SpatialHit hit);

        /// <summary>
        /// Moves the shape from its centre along <paramref name="direction"/> for <paramref name="distance"/> and writes what it touches into
        /// <paramref name="results"/>, nearest first (a fast projectile or a ray never tunnels through a thin wall). A shape of radius 0 is a ray.
        /// Each hit gives the point and normal of the contact and the distance travelled to reach it. Returns how many it wrote, at most the buffer's length.
        /// </summary>
        int Sweep(in SpatialShape shape, Vector3 direction, float distance, in QueryFilter filter, SpatialHit[] results);
    }
}
