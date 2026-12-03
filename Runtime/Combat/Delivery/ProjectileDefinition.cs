using BBUnity.Content;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>When a projectile's damage is worked out.</summary>
    public enum DamageSnapshot {
        /// <summary>When it lands, as a swing's is: the attacker's statistics at that moment (an attacker that has gone gives the numbers from launch).</summary>
        AtImpact,
        /// <summary>When it is fired: killing the shooter or swapping the weapon changes nothing about an arrow already in flight.</summary>
        AtLaunch
    }

    /// <summary>How a projectile's flight can end in a detonation.</summary>
    [System.Flags]
    public enum DetonationTriggers {
        None = 0,
        /// <summary>It lands on a receiver and stops there.</summary>
        Struck = 1,
        /// <summary>It ends against a surface (the ground, a wall, a stuck arrow's wall).</summary>
        Surface = 2,
        /// <summary>It runs out of range or lifetime.</summary>
        Expiry = 4
    }

    /// <summary>
    /// A projectile as data: the prefab and how it flies, what it stops on and how it is fired. Shared by every action that fires it; a
    /// projectile is not saved, so it has no id. Homing arrives with targeting.
    /// </summary>
    [CreateAssetMenu(fileName = "Projectile_", menuName = "BBUnity/Combat/Projectile Definition")]
    public sealed class ProjectileDefinition : ScriptableObject {

        [Header("Prefab")]
        [SerializeField, Tooltip("The projectile prefab. It needs a ProjectileBody (2D: ProjectileBody2D).")] private AssetRef<GameObject> _prefab;
        [SerializeField, Min(1), Tooltip("Instances made ahead, in the session's shared pool.")] private int _poolStartingSize = 4;
        [SerializeField, Min(1), Tooltip("The most instances in flight at once; firing beyond it fires nothing.")] private int _poolMaximumSize = 32;

        [Header("Flight")]
        [SerializeField, Min(0f), Tooltip("Units per second at launch.")] private float _speed = 12f;
        [SerializeField, Tooltip("Units per second squared along the direction of travel (a rocket speeding up). Negative slows it.")] private float _acceleration;
        [SerializeField, Min(0f), Tooltip("Share of its speed lost each second.")] private float _drag;
        [SerializeField, Tooltip("Units per second squared (an arrow dropping: 0, -9.8).")] private Vector2 _gravity;
        [SerializeField, Min(0f), Tooltip("The furthest it travels, in units. 0 is no limit.")] private float _maximumRange = 15f;
        [SerializeField, Min(0f), Tooltip("Seconds in the air before it expires. 0 is no limit.")] private float _lifetime = 3f;
        [SerializeReference] private ProjectileMotion _motion = new StraightMotion();

        [Header("Contact")]
        [SerializeField, Min(0f), Tooltip("The radius of the swept circle, in units. 0 is a point.")] private float _radius = 0.1f;
        [SerializeField, Tooltip("What it can touch: the hurtboxes and the ground.")] private LayerMask _collisionLayers = ~0;
        [SerializeField, Tooltip("Whether it touches trigger colliders (hurtboxes often are).")] private bool _includeTriggers = true;
        [SerializeField, Min(0), Tooltip("Receivers it passes through after the first, each hit once. 0 stops it on the first.")] private int _pierce;
        [SerializeField, Min(0), Tooltip("Surfaces it bounces off before it stops.")] private int _bounces;
        [SerializeField, Range(0f, 1f), Tooltip("The share of its speed it keeps after a bounce.")] private float _bounciness = 0.6f;
        [SerializeField, Tooltip("It stays in the surface it hits (an arrow in a wall) instead of ending.")] private bool _sticks;
        [SerializeField, Min(0f), Tooltip("Seconds a stuck projectile stays.")] private float _stickSeconds = 3f;
        [SerializeField, Min(0f), Tooltip("Seconds after launch in which it passes through its own firer.")] private float _ignoreOwnerSeconds = 0.1f;
        [SerializeField] private DamageSnapshot _snapshot = DamageSnapshot.AtImpact;

        [Header("Firing")]
        [SerializeField, Min(1), Tooltip("Projectiles per use (a three-arrow volley, a shotgun).")] private int _count = 1;
        [SerializeField, Min(0f), Tooltip("The arc the projectiles of one use are spread over, in degrees.")] private float _spreadDegrees;
        [SerializeField, Min(0f), Tooltip("A random wobble to each projectile's direction, up to this many degrees either way (from the combat random stream).")] private float _jitterDegrees;
        [SerializeField, Min(0f), Tooltip("Seconds between the projectiles of one use. 0 fires them together.")] private float _staggerSeconds;

        [Header("Homing")]
        [SerializeField, Tooltip("Steers toward a target when its turn rate is above zero.")] private HomingSettings _homing = new HomingSettings();

        [Header("Detonation")]
        [SerializeField, Tooltip("When the flight's end sets off the area below. None never detonates.")] private DetonationTriggers _detonateOn;
        [SerializeField, Tooltip("Resolved at the point where the flight ended, for the firing action (its damage, falloff and team rules). The direct hit, if any, still lands as well.")] private AreaDelivery _detonation = new AreaDelivery();

        public HomingSettings Homing => _homing ?? (_homing = new HomingSettings());
        public AssetRef<GameObject> Prefab => _prefab;
        public DetonationTriggers DetonateOn => _detonateOn;
        public AreaDelivery Detonation => _detonation;

        /// <summary>Whether a flight that ended this way sets off the detonation.</summary>
        public bool Detonates(ProjectileEnd end) {
            if (_detonation == null) return false;
            switch (end) {
                case ProjectileEnd.Struck: return (_detonateOn & DetonationTriggers.Struck) != 0;
                case ProjectileEnd.Surface: return (_detonateOn & DetonationTriggers.Surface) != 0;
                case ProjectileEnd.Lifetime:
                case ProjectileEnd.Range: return (_detonateOn & DetonationTriggers.Expiry) != 0;
                default: return false;
            }
        }
        public int PoolStartingSize => _poolStartingSize;
        public int PoolMaximumSize => _poolMaximumSize;
        public float Speed => _speed;
        public float Acceleration => _acceleration;
        public float Drag => _drag;
        public Vector2 Gravity => _gravity;
        public float MaximumRange => _maximumRange;
        public float Lifetime => _lifetime;
        public ProjectileMotion Motion => _motion;
        public float Radius => _radius;
        public LayerMask CollisionLayers => _collisionLayers;
        public bool IncludeTriggers => _includeTriggers;
        public int Pierce => _pierce;
        public int Bounces => _bounces;
        public float Bounciness => _bounciness;
        public bool Sticks => _sticks;
        public float StickSeconds => _stickSeconds;
        public float IgnoreOwnerSeconds => _ignoreOwnerSeconds;
        public DamageSnapshot Snapshot => _snapshot;
        public int Count => _count;
        public float SpreadDegrees => _spreadDegrees;
        public float JitterDegrees => _jitterDegrees;
        public float StaggerSeconds => _staggerSeconds;
    }
}
