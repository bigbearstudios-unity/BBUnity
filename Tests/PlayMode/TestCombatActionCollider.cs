using BBUnity.Combat;
using UnityEngine;

namespace BBUnity.Combat.Tests {

    /// <summary>An attack collider with no physics, for tests that need a collider prefab to point at.</summary>
    public class TestCombatActionCollider : CombatActionCollider {

        /// <summary>Makes contact with <paramref name="other"/> as a physics callback would.</summary>
        public void Touch(GameObject other) { ProcessHit(other); }
    }
}
