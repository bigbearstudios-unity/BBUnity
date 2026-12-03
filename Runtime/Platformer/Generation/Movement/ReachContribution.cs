using System.Collections.Generic;
using BBUnity.Movement;
using UnityEngine;

namespace BBUnity.Platformer.Generation.Movement {

    /// <summary>What abilities add to what a body can reach, in world units and seconds.</summary>
    public struct ReachContribution {
        public int AirJumps;
        public float AirJumpScale;
        public float DashDistance;
        public float DashSeconds;

        /// <summary>Adds extra jumps; the weakest jump's strength is used for all of them, so the reach is never overstated.</summary>
        public void AddAirJumps(int count, float scale) {
            if (count <= 0 || scale <= 0f) return;
            AirJumpScale = AirJumps == 0 ? scale : Mathf.Min(AirJumpScale, scale);
            AirJumps += count;
        }

        /// <summary>Offers a dash usable in the air. The longest one counts.</summary>
        public void OfferDash(float distance, float seconds) {
            if (distance <= DashDistance || seconds <= 0f) return;
            DashDistance = distance;
            DashSeconds = seconds;
        }

        /// <summary>
        /// What the abilities add together. The 2D <see cref="Jump"/> and <see cref="Dash"/> are read here; any other ability says for
        /// itself through <see cref="IReachContributor"/>. A dash only the ground allows adds nothing: no gap is crossed with it.
        /// </summary>
        public static ReachContribution Of(IReadOnlyList<MovementAbilityDefinition> abilities) {
            var total = new ReachContribution();
            if (abilities == null) return total;

            for (var i = 0; i < abilities.Count; i++) {
                switch (abilities[i]) {
                    case IReachContributor contributor:
                        contributor.Contribute(ref total);
                        break;
                    case Jump jump:
                        total.AddAirJumps(jump.AirJumps, jump.AirJumpScale);
                        break;
                    case Dash dash when dash.Use != DashUse.GroundOnly:
                        total.OfferDash(dash.ReachDistance, dash.ReachSeconds);
                        break;
                }
            }
            return total;
        }
    }

    /// <summary>An ability that tells level generation and path finding what it adds to a body's reach.</summary>
    public interface IReachContributor {
        void Contribute(ref ReachContribution reach);
    }
}
