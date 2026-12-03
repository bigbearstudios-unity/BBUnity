using UnityEngine;

namespace BBUnity.Combat {

    public enum SpatialShapeKind {
        Circle,
        Box,
    }

    /// <summary>
    /// A shape to ask a spatial query about: a circle (sphere in 3D) or a box, at a position. Positions are
    /// <c>Vector3</c> and a 2D query reads x and y; the box angle is in degrees around the view axis.
    /// </summary>
    public readonly struct SpatialShape {

        private SpatialShape(SpatialShapeKind kind, Vector3 center, float radius, Vector3 size, float angleDegrees) {
            Kind = kind;
            Center = center;
            Radius = radius;
            Size = size;
            AngleDegrees = angleDegrees;
        }

        public SpatialShapeKind Kind { get; }

        public Vector3 Center { get; }

        /// <summary>The radius of a circle; 0 for a box.</summary>
        public float Radius { get; }

        /// <summary>The full width, height and depth of a box; zero for a circle.</summary>
        public Vector3 Size { get; }

        public float AngleDegrees { get; }

        public static SpatialShape Circle(Vector3 center, float radius) {
            return new SpatialShape(SpatialShapeKind.Circle, center, radius, Vector3.zero, 0f);
        }

        public static SpatialShape Box(Vector3 center, Vector3 size, float angleDegrees = 0f) {
            return new SpatialShape(SpatialShapeKind.Box, center, 0f, size, angleDegrees);
        }
    }
}
