using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Movement {

    /// <summary>The layers a movement controller collides with and probes, and how close counts as touching.</summary>
    [CreateAssetMenu(menuName = "BBUnity/Movement/Collision Profile Definition", fileName = "CollisionProfile")]
    public sealed class CollisionProfileDefinition : NamedDefinition {

        [SerializeField, Tooltip("Solid ground, walls and ceilings.")] private LayerMask _ground;
        [SerializeField, Tooltip("Platforms that can be jumped up through and dropped down through.")] private LayerMask _oneWayPlatform;
        [SerializeField] private LayerMask _wall;
        [SerializeField] private LayerMask _water;
        [SerializeField] private LayerMask _climbable;
        [SerializeField] private LayerMask _hazard;
        [SerializeField, Min(0f), Tooltip("How far the ground and ceiling probes reach beyond the body.")] private float _skinDistance = 0.05f;

        public LayerMask Ground => _ground;
        public LayerMask OneWayPlatform => _oneWayPlatform;
        public LayerMask Wall => _wall;
        public LayerMask Water => _water;
        public LayerMask Climbable => _climbable;
        public LayerMask Hazard => _hazard;
        public float SkinDistance => _skinDistance;

        public void Configure(LayerMask ground, LayerMask oneWayPlatform, float skinDistance) {
            _ground = ground;
            _oneWayPlatform = oneWayPlatform;
            _skinDistance = skinDistance;
        }
    }
}
