using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// A projectile placed in the 2D plane: its position follows the flight and it turns to face the way it travels (the sprite's right is
    /// forward). Not a rigidbody: the tick service moves it and sweeps for contacts through <c>SpatialQuery2D</c>.
    /// </summary>
    [AddComponentMenu("BBUnity/Combat/Projectile Body 2D")]
    public class ProjectileBody2D : ProjectileBody {

        protected override void ApplyPose(Vector2 position, Vector2 heading) {
            var z = transform.position.z;
            transform.position = new Vector3(position.x, position.y, z);
            if (heading.sqrMagnitude > 0f) {
                transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg);
            }
        }
    }
}
