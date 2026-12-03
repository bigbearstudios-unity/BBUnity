using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>What a ray found.</summary>
    public readonly struct TraceResult {

        public TraceResult(float distance, Vector2 end, int landed, bool blocked) {
            Distance = distance;
            End = end;
            Landed = landed;
            Blocked = blocked;
        }

        /// <summary>How far it got: the range, the wall, or the last thing it could not pass.</summary>
        public float Distance { get; }

        public Vector2 End { get; }

        /// <summary>Hits that landed.</summary>
        public int Landed { get; }

        /// <summary>It ended on the world, not at its range.</summary>
        public bool Blocked { get; }
    }

    /// <summary>
    /// A ray or a swept circle through the world, shared by hitscan and beam: the nearest contact first, the damage cut by a falloff over the range,
    /// ending on a surface or after the pierce count of receivers. A refused hit (a friend) is passed through and does not use up the pierce.
    /// </summary>
    public static class RayTrace {

        public static TraceResult Run(ISpatialQuery spatial, Vector2 from, Vector2 direction, float range, float radius, in QueryFilter filter,
                                      SpatialHit[] buffer, DeliveryContacts contacts, int pierce, Falloff falloff) {
            direction = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.right;
            var count = spatial.Sweep(SpatialShape.Circle(from, radius), direction, range, filter, buffer);
            var distance = range;
            var blocked = false;
            var landed = 0;

            for (var i = 0; i < count; i++) {
                var hit = buffer[i];
                var kind = contacts.Classify(hit);
                if (kind == ContactKind.Ignore) continue;
                if (kind == ContactKind.Surface) {
                    distance = hit.Distance;
                    blocked = true;
                    break;
                }

                contacts.Scale = falloff != null && range > 0f ? falloff.Evaluate(hit.Distance / range) : 1f;
                if (!contacts.Land(hit)) continue;
                landed++;
                if (landed > pierce) {
                    distance = hit.Distance;
                    break;
                }
            }

            return new TraceResult(distance, from + direction * distance, landed, blocked);
        }
    }
}
