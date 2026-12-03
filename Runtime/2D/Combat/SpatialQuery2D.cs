using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>
    /// <see cref="ISpatialQuery"/> over <c>Physics2D</c>. It reads x and y of every position. It owns its buffers, so a query
    /// allocates nothing; a shape that touches more than <see cref="BufferSize"/> colliders is cut off at that many.
    /// </summary>
    public sealed class SpatialQuery2D : ISpatialQuery {

        public const int BufferSize = 128;

        private readonly Collider2D[] _colliders = new Collider2D[BufferSize];
        private readonly SpatialHit[] _hits = new SpatialHit[BufferSize];
        private readonly RaycastHit2D[] _casts = new RaycastHit2D[BufferSize];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void RegisterAsDefault() {
            SpatialQueryDefaults.Factory = () => new SpatialQuery2D();
        }

        public int Overlap(in SpatialShape shape, in QueryFilter filter, SpatialHit[] results) {
            if (results == null || results.Length == 0) { return 0; }

            var contact = new ContactFilter2D {
                useLayerMask = true,
                layerMask = filter.Layers,
                useTriggers = filter.IncludeTriggers,
            };

            Vector2 center = shape.Center;
            int found = shape.Kind == SpatialShapeKind.Circle
                ? Physics2D.OverlapCircle(center, shape.Radius, contact, _colliders)
                : Physics2D.OverlapBox(center, (Vector2)shape.Size, shape.AngleDegrees, contact, _colliders);

            int written = 0;
            for (int i = 0; i < found && written < results.Length; i++) {
                Collider2D collider = _colliders[i];
                _colliders[i] = null;
                if (collider == null) { continue; }

                GameObject receiver = collider.gameObject;
                if (receiver == filter.Ignore) { continue; }

                Vector2 closest = collider.ClosestPoint(center);
                results[written++] = new SpatialHit(receiver, closest, Vector2.Distance(center, closest));
            }

            return written;
        }

        public bool Nearest(Vector3 point, float maxDistance, in QueryFilter filter, out SpatialHit hit) {
            hit = default;
            int count = Overlap(SpatialShape.Circle(point, maxDistance), filter, _hits);

            bool any = false;
            for (int i = 0; i < count; i++) {
                if (!any || _hits[i].Distance < hit.Distance) {
                    hit = _hits[i];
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

            var contact = new ContactFilter2D {
                useLayerMask = true,
                layerMask = filter.Layers,
                useTriggers = filter.IncludeTriggers,
            };

            Vector2 origin = shape.Center;
            int found;
            if (shape.Kind == SpatialShapeKind.Box) {
                found = Physics2D.BoxCast(origin, (Vector2)shape.Size, shape.AngleDegrees, heading, contact, _casts, distance);
            } else if (shape.Radius > 0f) {
                found = Physics2D.CircleCast(origin, shape.Radius, heading, contact, _casts, distance);
            } else {
                found = Physics2D.Raycast(origin, heading, contact, _casts, distance);
            }

            // Nearest first: an insertion into the caller's buffer, which is small.
            int written = 0;
            for (int i = 0; i < found; i++) {
                RaycastHit2D cast = _casts[i];
                _casts[i] = default;
                if (cast.collider == null) { continue; }

                GameObject receiver = cast.collider.gameObject;
                if (receiver == filter.Ignore) { continue; }

                var hit = new SpatialHit(receiver, cast.point, cast.distance, cast.normal);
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
