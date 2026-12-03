using BBUnity.Pools;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// Draws a delivery with a pooled effect. A segment (a tracer, a beam) is a prefab one unit long along its right, stretched to the length of
    /// the ray; the logic never reads what is drawn. A telegraph is posed from the same shape as the hit, so the two cannot disagree.
    /// </summary>
    public static class DeliveryVisuals {

        /// <summary>Spawns the prefab as a segment from one point to another. Null when it could not spawn.</summary>
        public static GameObject Segment(CombatActionController controller, string name, GameObject prefab, Vector2 from, Vector2 to) {
            var instance = controller.SpawnPooled(name, prefab, new Vector3(from.x, from.y, controller.transform.position.z));
            if (instance != null) PoseSegment(instance, from, to);
            return instance;
        }

        public static void PoseSegment(GameObject instance, Vector2 from, Vector2 to) {
            var along = to - from;
            var length = along.magnitude;
            var transform = instance.transform;
            transform.position = new Vector3(from.x, from.y, transform.position.z);
            if (length > 0f) transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg);
            transform.localScale = new Vector3(length, 1f, 1f);
        }

        /// <summary>Poses an effect on an area's shape: where it is, which way it points and how big it is.</summary>
        public static void PoseArea(GameObject instance, AreaShape shape, Vector2 centre, Vector2 aim) {
            Vector2 position;
            float angle;
            shape.Pose(centre, aim, out position, out angle);
            var transform = instance.transform;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
            transform.localScale = shape.TelegraphScale;
        }

        /// <summary>Gives a pooled effect back (a beam that ended, a telegraph that has done its job).</summary>
        public static void Release(GameObject instance) {
            if (instance == null) return;
            var pooled = instance.GetComponent<PoolBehavior>();
            if (pooled != null) {
                pooled.ReturnToPool();
            } else {
                instance.SetActive(false);
            }
        }
    }
}
