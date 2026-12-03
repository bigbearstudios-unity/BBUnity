using System.Collections.Generic;
using BBUnity.Combat;
using UnityEngine;

namespace BBUnity.TestSupport {

    /// <summary>
    /// The null dimension: an <see cref="ISpatialQuery"/> with no physics that answers from a list the test fills with
    /// <see cref="Add"/>. Each body is a circle (a position and a radius) on a game object, so a combat, targeting or AI test
    /// can run on the neutral Core code alone. A shape overlaps a body when their distance is within the body's radius (a box
    /// uses its bounding circle).
    /// </summary>
    public sealed class NullSpatialQuery : ISpatialQuery {

        private struct Body {
            public GameObject Object;
            public Vector3 Position;
            public float Radius;
        }

        private readonly List<Body> _bodies = new List<Body>();

        public int Count => _bodies.Count;

        public void Add(GameObject body, Vector3 position, float radius = 0.5f) {
            _bodies.Add(new Body { Object = body, Position = position, Radius = radius });
        }

        public void Clear() {
            _bodies.Clear();
        }

        public int Overlap(in SpatialShape shape, in QueryFilter filter, SpatialHit[] results) {
            if (results == null) { return 0; }

            float reach = shape.Kind == SpatialShapeKind.Circle ? shape.Radius : Mathf.Max(shape.Size.x, shape.Size.y, shape.Size.z) * 0.5f;
            int written = 0;
            for (int i = 0; i < _bodies.Count && written < results.Length; i++) {
                Body body = _bodies[i];
                if (!filter.Allows(body.Object)) { continue; }

                float distance = Vector3.Distance(shape.Center, body.Position);
                if (distance > reach + body.Radius) { continue; }

                results[written++] = new SpatialHit(body.Object, body.Position, Mathf.Max(0f, distance - body.Radius));
            }

            return written;
        }

        public bool Nearest(Vector3 point, float maxDistance, in QueryFilter filter, out SpatialHit hit) {
            hit = default;
            bool any = false;

            for (int i = 0; i < _bodies.Count; i++) {
                Body body = _bodies[i];
                if (!filter.Allows(body.Object)) { continue; }

                float distance = Mathf.Max(0f, Vector3.Distance(point, body.Position) - body.Radius);
                if (distance > maxDistance) { continue; }

                if (!any || distance < hit.Distance) {
                    hit = new SpatialHit(body.Object, body.Position, distance);
                    any = true;
                }
            }

            return any;
        }

        public int Sweep(in SpatialShape shape, Vector3 direction, float distance, in QueryFilter filter, SpatialHit[] results) {
            if (results == null || results.Length == 0 || distance <= 0f) { return 0; }

            Vector2 heading = direction;
            if (heading.sqrMagnitude < 1e-12f) { return 0; }
            heading.Normalize();

            Vector2 origin = shape.Center;
            float reach = shape.Kind == SpatialShapeKind.Circle ? shape.Radius : Mathf.Max(shape.Size.x, shape.Size.y) * 0.5f;
            int written = 0;
            for (int i = 0; i < _bodies.Count; i++) {
                Body body = _bodies[i];
                if (!filter.Allows(body.Object)) { continue; }

                // The swept circle against the body's circle: the first time their centres are within the two radii.
                Vector2 toBody = (Vector2)body.Position - origin;
                float radius = body.Radius + reach;
                float along = Vector2.Dot(toBody, heading);
                float closest = toBody.sqrMagnitude - along * along;
                if (closest > radius * radius) { continue; }

                float half = Mathf.Sqrt(radius * radius - closest);
                float travelled = toBody.sqrMagnitude <= radius * radius ? 0f : along - half;
                if (travelled < 0f || travelled > distance) { continue; }

                Vector2 centre = origin + heading * travelled;
                Vector2 normal = centre - (Vector2)body.Position;
                normal = normal.sqrMagnitude > 1e-12f ? normal.normalized : -heading;
                Vector2 point = (Vector2)body.Position + normal * body.Radius;
                var hit = new SpatialHit(body.Object, point, travelled, normal);

                int at = written < results.Length ? written : results.Length - 1;
                if (written >= results.Length && results[at].Distance <= hit.Distance) { continue; }
                while (at > 0 && results[at - 1].Distance > hit.Distance) {
                    results[at] = results[at - 1];
                    at--;
                }
                results[at] = hit;
                if (written < results.Length) { written++; }
            }

            return written;
        }
    }
}
