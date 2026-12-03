using System;
using System.Collections.Generic;

using UnityEngine;
using BBUnity.Movement;


namespace BBUnity.Platformer.Generation.Movement {

    public enum MovementProfileMode {
        FromController,
        Manual,
        FromProfile
    }

    /// <summary>
    /// Where a template gets its movement profile: read from the player's real controller (so the
    /// level always matches how the player actually moves), or typed in by hand (for testing, or
    /// before a player exists). The controller reports world units, so the cell size converts
    /// them to cells.
    /// </summary>
    [Serializable]
    public class MovementProfileSource {

        [SerializeField]
        private MovementProfileMode _mode = MovementProfileMode.Manual;

        [SerializeField, Tooltip("The player prefab's movement controller. Its jump and run numbers and capsule size are read from it.")]
        private PlatformingMovementController _controller;

        [SerializeField, Tooltip("The player's movement profile. Its jump and run numbers and body size are read from it.")]
        private MovementProfileDefinition _profile;

        [SerializeField, Tooltip("Plan with the profile's own abilities (extra jumps, air dash). Turn off for a level that must be finished without them.")]
        private bool _includeAbilities = true;

        [SerializeField, Min(0.01f), Tooltip("World units per grid cell — the tile size.")]
        private float _cellSize = 1f;

        [SerializeField]
        private PlatformerMovementProfile _manual = PlatformerMovementProfile.Default;

        public MovementProfileSource() { }

        public MovementProfileSource(PlatformerMovementProfile manual) {
            _mode = MovementProfileMode.Manual;
            _manual = manual;
        }

        public float CellSize {
            get { return _cellSize; }
        }

        public PlatformerMovementProfile Resolve() {
            if (_mode == MovementProfileMode.FromController && _controller != null) {
                return FromController(_controller, _cellSize);
            }

            if (_mode == MovementProfileMode.FromProfile && _profile != null) {
                return FromProfile(_profile, _cellSize, _includeAbilities ? _profile.Abilities : null);
            }

            return _manual;
        }

        public static PlatformerMovementProfile FromProfile(MovementProfileDefinition profile, float cellSize) {
            return FromProfile(profile, cellSize, profile.Abilities);
        }

        /// <summary>The profile's numbers with the reach of <paramref name="abilities"/>: what a player has at some point of the game.</summary>
        public static PlatformerMovementProfile FromProfile(MovementProfileDefinition profile, float cellSize, IReadOnlyList<MovementAbilityDefinition> abilities) {
            cellSize = Mathf.Max(0.01f, cellSize);
            MovementNumbers numbers = profile.Numbers;

            return new PlatformerMovementProfile(
                numbers.JumpSpeed / cellSize,
                numbers.Gravity / cellSize,
                numbers.TopSpeed / cellSize,
                numbers.MaximumFallSpeed / cellSize,
                Mathf.Max(1, Mathf.CeilToInt(profile.BodySize.x / cellSize - 0.001f)),
                Mathf.Max(1, Mathf.CeilToInt(profile.BodySize.y / cellSize - 0.001f))
            ).With(ReachContribution.Of(abilities), cellSize);
        }

        public static PlatformerMovementProfile FromController(PlatformingMovementController controller, float cellSize) {
            cellSize = Mathf.Max(0.01f, cellSize);

            int bodyWidth = 1, bodyHeight = 2;
            CapsuleCollider2D capsule = controller.GetComponent<CapsuleCollider2D>();
            if (capsule != null) {
                bodyWidth = Mathf.Max(1, Mathf.CeilToInt(capsule.size.x / cellSize - 0.001f));
                bodyHeight = Mathf.Max(1, Mathf.CeilToInt(capsule.size.y / cellSize - 0.001f));
            }

            return new PlatformerMovementProfile(
                controller.JumpSpeed / cellSize,
                controller.AirborneGravity / cellSize,
                controller.MaximumHorizontalSpeed / cellSize,
                controller.MaximumFallSpeed / cellSize,
                bodyWidth,
                bodyHeight
            );
        }
    }
}
