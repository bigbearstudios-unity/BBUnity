using System;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    public enum AreaShapeKind {
        /// <summary>Everything within the radius.</summary>
        Circle,
        /// <summary>An upright box of the width and height, centred on the area.</summary>
        Box,
        /// <summary>A wedge of the radius, as wide as the cone angle, pointing along the aim.</summary>
        Cone,
        /// <summary>Between the inner and the outer radius (a shockwave that leaves the middle alone).</summary>
        Ring,
        /// <summary>From the centre along the aim for the length, as wide as the width (a sweep, a lance).</summary>
        Line
    }

    /// <summary>
    /// The shape of an area: one definition answers "what does it cover" (<see cref="Contains"/>, <see cref="Bounds"/>) and "what is drawn"
    /// (<see cref="TelegraphScale"/>, <see cref="Pose"/>), so a telegraph can never disagree with the hit. In the 2D plane; the 3D dimension reads x and z.
    /// </summary>
    [Serializable]
    public sealed class AreaShape {

        [SerializeField] private AreaShapeKind _kind = AreaShapeKind.Circle;
        [SerializeField, Min(0f), Tooltip("Circle, cone and ring: the outer radius.")] private float _radius = 2f;
        [SerializeField, Min(0f), Tooltip("Ring: the radius left empty in the middle.")] private float _innerRadius = 1f;
        [SerializeField, Range(1f, 360f), Tooltip("Cone: the full angle, in degrees.")] private float _coneDegrees = 90f;
        [SerializeField, Min(0f), Tooltip("Box and line: the extent across.")] private float _width = 2f;
        [SerializeField, Min(0f), Tooltip("Box: the height. Line: how far it reaches along the aim.")] private float _length = 2f;

        public AreaShape() { }

        public static AreaShape Circle(float radius) {
            return new AreaShape { _kind = AreaShapeKind.Circle, _radius = radius };
        }

        public static AreaShape Ring(float inner, float outer) {
            return new AreaShape { _kind = AreaShapeKind.Ring, _innerRadius = inner, _radius = outer };
        }

        public static AreaShape Cone(float radius, float degrees) {
            return new AreaShape { _kind = AreaShapeKind.Cone, _radius = radius, _coneDegrees = degrees };
        }

        public static AreaShape Box(float width, float height) {
            return new AreaShape { _kind = AreaShapeKind.Box, _width = width, _length = height };
        }

        public static AreaShape Line(float length, float width) {
            return new AreaShape { _kind = AreaShapeKind.Line, _length = length, _width = width };
        }

        public AreaShapeKind Kind => _kind;

        /// <summary>How far the shape reaches from its centre, which a falloff is measured against.</summary>
        public float Extent {
            get {
                switch (_kind) {
                    case AreaShapeKind.Box: return 0.5f * Mathf.Sqrt(_width * _width + _length * _length);
                    case AreaShapeKind.Line: return _length;
                    default: return _radius;
                }
            }
        }

        /// <summary>The query shape that holds everything the area could cover; <see cref="Contains"/> then cuts it exactly.</summary>
        public SpatialShape Bounds(Vector2 centre, Vector2 aim) {
            switch (_kind) {
                case AreaShapeKind.Box:
                    return SpatialShape.Box(centre, new Vector3(_width, _length, 0f));
                case AreaShapeKind.Line: {
                    var forward = Forward(aim);
                    return SpatialShape.Box(centre + forward * (_length * 0.5f), new Vector3(_length, _width, 0f), Angle(forward));
                }
                default:
                    return SpatialShape.Circle(centre, _radius);
            }
        }

        /// <summary>Whether a point is inside the shape.</summary>
        public bool Contains(Vector2 centre, Vector2 aim, Vector2 point) {
            var offset = point - centre;
            switch (_kind) {
                case AreaShapeKind.Circle:
                    return offset.magnitude <= _radius;
                case AreaShapeKind.Ring: {
                    var distance = offset.magnitude;
                    return distance <= _radius && distance >= _innerRadius;
                }
                case AreaShapeKind.Cone: {
                    if (offset.magnitude > _radius) return false;
                    if (offset.sqrMagnitude < 1e-8f) return true;
                    return Vector2.Angle(Forward(aim), offset) <= _coneDegrees * 0.5f + 1e-3f;
                }
                case AreaShapeKind.Box:
                    return Mathf.Abs(offset.x) <= _width * 0.5f && Mathf.Abs(offset.y) <= _length * 0.5f;
                default: {
                    var forward = Forward(aim);
                    var along = Vector2.Dot(offset, forward);
                    var across = forward.x * offset.y - forward.y * offset.x;
                    return along >= 0f && along <= _length && Mathf.Abs(across) <= _width * 0.5f;
                }
            }
        }

        /// <summary>The size an effect drawn as a unit square or circle is scaled to, so it covers exactly the shape.</summary>
        public Vector3 TelegraphScale {
            get {
                switch (_kind) {
                    case AreaShapeKind.Box: return new Vector3(_width, _length, 1f);
                    case AreaShapeKind.Line: return new Vector3(_length, _width, 1f);
                    default: return new Vector3(_radius * 2f, _radius * 2f, 1f);
                }
            }
        }

        /// <summary>Where an effect drawn on the shape sits and how it turns (degrees about the view axis): a line's middle and a cone's point follow the aim.</summary>
        public void Pose(Vector2 centre, Vector2 aim, out Vector2 position, out float angleDegrees) {
            var forward = Forward(aim);
            switch (_kind) {
                case AreaShapeKind.Line:
                    position = centre + forward * (_length * 0.5f);
                    angleDegrees = Angle(forward);
                    break;
                case AreaShapeKind.Cone:
                    position = centre;
                    angleDegrees = Angle(forward);
                    break;
                default:
                    position = centre;
                    angleDegrees = 0f;
                    break;
            }
        }

        private static Vector2 Forward(Vector2 aim) {
            return aim.sqrMagnitude > 0f ? aim.normalized : Vector2.right;
        }

        private static float Angle(Vector2 forward) {
            return Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg;
        }
    }
}
