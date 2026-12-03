using System;
using System.Collections.Generic;
using BBUnity.Movement;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Movement {

    /// <summary>
    /// Checks that each platforming body can actually collide with what its collision profile names: the masks are set, the body's own layer
    /// is not one it probes as ground, and the 2D collision matrix does not ignore it. It reports and changes nothing.
    /// </summary>
    public static class CollisionSetupCheck {

        /// <summary>The problems for one body. <paramref name="ignores"/> answers whether the collision matrix ignores two layers.</summary>
        public static List<string> Problems(int bodyLayer, LayerMask ground, LayerMask oneWayPlatform, Func<int, int, bool> ignores) {
            if (ignores == null) throw new ArgumentNullException(nameof(ignores));
            var problems = new List<string>();
            if (ground.value == 0) problems.Add("No ground layer is set, so the body can never be grounded.");
            if ((ground.value & (1 << bodyLayer)) != 0) problems.Add("The body's own layer '" + LayerMask.LayerToName(bodyLayer) + "' is in the ground layers.");
            if ((ground.value & oneWayPlatform.value) != 0) problems.Add("A layer is both ground and one-way platform, so dropping through it cannot work.");

            var solid = ground.value | oneWayPlatform.value;
            for (var layer = 0; layer < 32; layer++) {
                if ((solid & (1 << layer)) != 0 && ignores(bodyLayer, layer)) {
                    problems.Add("The 2D collision matrix ignores '" + LayerMask.LayerToName(bodyLayer) + "' against '" + LayerMask.LayerToName(layer) + "', so the body falls through it.");
                }
            }
            return problems;
        }

        [MenuItem("BBUnity/In Development/Movement/Check Collision Setup")]
        private static void CheckProject() {
            var bodies = 0;
            var found = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" })) {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                foreach (var controller in prefab.GetComponentsInChildren<PlatformingMovementController>(true)) {
                    bodies++;
                    foreach (var problem in Problems(controller.gameObject.layer, controller.GroundLayers, controller.PlatformLayers, Physics2D.GetIgnoreLayerCollision)) {
                        found++;
                        Debug.LogWarning(path + ": " + problem, prefab);
                    }
                }
            }
            Debug.Log("Collision setup: checked " + bodies + " body(ies), " + found + " problem(s).");
        }
    }
}
