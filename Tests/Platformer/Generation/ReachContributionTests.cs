using System.Collections.Generic;
using BBUnity.Movement;
using BBUnity.Platformer.Generation.Movement;
using NUnit.Framework;

namespace BBUnity.Platformer.Generation.Tests {

    public class ReachContributionTests {

        private static PlatformerMovementProfile With(params MovementAbilityDefinition[] abilities) {
            return PlatformerMovementProfile.Default.With(ReachContribution.Of(abilities), 1f);
        }

        [Test]
        public void No_abilities_change_nothing() {
            var plain = PlatformerMovementProfile.Default;
            var with = PlatformerMovementProfile.Default.With(ReachContribution.Of(new List<MovementAbilityDefinition>()), 1f);

            Assert.That(with.MaxJumpHeight, Is.EqualTo(plain.MaxJumpHeight));
            Assert.That(with.MaxJumpDistance, Is.EqualTo(plain.MaxJumpDistance));
        }

        [Test]
        public void A_double_jump_doubles_the_height_and_goes_further() {
            var plain = PlatformerMovementProfile.Default;
            var with = With(new Jump(1));

            Assert.That(with.MaxJumpHeight, Is.EqualTo(plain.MaxJumpHeight * 2f).Within(0.001f));
            Assert.That(with.MaxJumpDistance, Is.GreaterThan(plain.MaxJumpDistance));
        }

        [Test]
        public void An_air_dash_goes_further_and_a_ground_dash_adds_nothing() {
            var plain = PlatformerMovementProfile.Default;

            Assert.That(With(new Dash(30f, 30f, 0f, 200)).MaxJumpDistance, Is.GreaterThan(plain.MaxJumpDistance));
            Assert.That(With(new Dash(30f, 30f, 0f, 200, DashUse.GroundOnly)).MaxJumpDistance, Is.EqualTo(plain.MaxJumpDistance));
        }

        [Test]
        public void A_dashs_distance_adds_the_slowing_part_to_the_steady_part() {
            // 20 slowing to 8 at 30 a second takes 0.4 s and covers 5.6; the other 0.1 s at 8 covers 0.8.
            Assert.That(new Dash(20f, 8f, 30f, 500).ReachDistance, Is.EqualTo(6.4f).Within(0.001f));
        }
    }
}
