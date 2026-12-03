using BBUnity.Identity;
using BBUnity.Movement;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Tests.Movement {

    /// <summary>The Jump and Dash abilities with no scene: a fixed step of 20 ms.</summary>
    public class MovementAbilityTests {

        private const float Step = 0.02f;
        private static readonly UniqueId Source = UniqueId.FromKey("test.source");

        private static MovementAbilities With(MovementAbilityDefinition ability) {
            var abilities = new MovementAbilities();
            abilities.Grant(ability, Source);
            return abilities;
        }

        [Test]
        public void A_dash_gives_the_same_speeds_as_slowing_by_hand_every_step() {
            var dash = new Dash(20f, 8f, 30f);
            var abilities = With(dash);
            Assert.That(abilities.TryStart(dash, Vector2.left, true), Is.True);

            var expected = 20f;
            for (var i = 0; i < 40; i++) {
                var step = abilities.Step(Step, true, out _);
                Assert.That(step.OwnsHorizontal, Is.True);
                Assert.That(step.OwnsVertical, Is.False);
                Assert.That(step.Velocity.x, Is.EqualTo(-expected), "step " + i);
                expected = Mathf.MoveTowards(expected, 8f, 30f * Step);
            }
            Assert.That(abilities.IsActive(dash), Is.True, "with no duration it runs until stopped");

            abilities.Stop();
            Assert.That(abilities.Step(Step, true, out _).OwnsHorizontal, Is.False);
        }

        [Test]
        public void A_timed_dash_ends_on_its_last_step_and_hands_back_part_of_its_speed() {
            var dash = new Dash(10f, 10f, 0f, durationMilliseconds: 100, endMomentum: 0.25f);
            var abilities = With(dash);
            abilities.TryStart(dash, Vector2.right, true);

            var steps = 0;
            var momentum = 1f;
            while (abilities.IsActive(dash) && steps < 100) {
                abilities.Step(Step, true, out momentum);
                steps++;
            }

            Assert.That(steps, Is.EqualTo(5));
            Assert.That(momentum, Is.EqualTo(0.25f));
        }

        [Test]
        public void Charges_come_back_after_the_cooldown() {
            var dash = new Dash(10f, 10f, 0f, durationMilliseconds: 20) { CooldownMilliseconds = 100 };
            var abilities = With(dash);

            Assert.That(abilities.TryStart(dash, Vector2.right, true), Is.True);
            abilities.Step(Step, true, out _);
            Assert.That(abilities.Check(dash, true), Is.EqualTo(AbilityUse.NoCharges));

            for (var i = 0; i < 4; i++) abilities.Step(Step, true, out _);
            Assert.That(abilities.Check(dash, true), Is.EqualTo(AbilityUse.Ready));
        }

        [Test]
        public void A_charge_that_refills_on_the_ground_waits_for_it() {
            var dash = new Dash(10f, 10f, 0f, durationMilliseconds: 20) { RefillOnGround = true };
            var abilities = With(dash);
            abilities.TryStart(dash, Vector2.right, false);

            for (var i = 0; i < 50; i++) abilities.Step(Step, false, out _);
            Assert.That(abilities.ChargesLeft(dash), Is.EqualTo(0));

            abilities.Step(Step, true, out _);
            Assert.That(abilities.ChargesLeft(dash), Is.EqualTo(1));
        }

        [Test]
        public void A_ground_dash_is_refused_in_the_air_and_an_ability_not_granted_is_refused() {
            var dash = new Dash(10f, 10f, 0f, use: DashUse.GroundOnly);
            var abilities = With(dash);

            Assert.That(abilities.Check(dash, false), Is.EqualTo(AbilityUse.WrongPlace));
            abilities.Revoke(Source);
            Assert.That(abilities.Check(dash, true), Is.EqualTo(AbilityUse.NotGranted));
        }

        // ---- the extra jump, in the motor ----

        private static readonly MovementContacts Floor = new MovementContacts { Ground = true, GroundNormal = Vector2.up };
        private static readonly MovementContacts Air = new MovementContacts { GroundNormal = Vector2.up };

        private static Vector2 Press(PlatformingMotor motor, MovementContacts contacts, MotorAbilities abilities) {
            motor.SetInput(0f, true, true, true);
            return motor.Step(MovementNumbers.Default, contacts, Step, 0f, abilities: abilities);
        }

        [Test]
        public void A_double_jump_gives_one_extra_jump_until_the_ground() {
            var motor = new PlatformingMotor();
            var abilities = new MotorAbilities { AirJumps = 1, AirJumpScale = 1f };

            Press(motor, Floor, abilities);
            Assert.That(motor.JumpedThisStep, Is.True);
            Assert.That(motor.AirJumpedThisStep, Is.False);

            Press(motor, Air, abilities);
            Assert.That(motor.AirJumpedThisStep, Is.True);

            Press(motor, Air, abilities);
            Assert.That(motor.JumpedThisStep, Is.False, "both jumps are spent");

            motor.SetInput(0f, false, false, true);
            motor.Step(MovementNumbers.Default, Floor, Step, 0f, abilities: abilities);
            Press(motor, Floor, abilities);
            Press(motor, Air, abilities);
            Assert.That(motor.AirJumpedThisStep, Is.True, "the ground gave it back");
        }

        [Test]
        public void With_no_jump_ability_there_is_no_jump_in_the_air() {
            var motor = new PlatformingMotor();

            Press(motor, Floor, default);
            Press(motor, Air, default);

            Assert.That(motor.JumpedThisStep, Is.False);
        }

        [Test]
        public void Walking_off_a_ledge_can_spend_the_extra_jump() {
            var motor = new PlatformingMotor();
            var abilities = new MotorAbilities { AirJumps = 1, AirJumpScale = 1f, WalkingOffUsesJump = true };
            motor.Step(MovementNumbers.Default, Floor, Step, 0f, abilities: abilities);

            // Past the 100 ms of coyote time.
            for (var i = 0; i < 10; i++) motor.Step(MovementNumbers.Default, Air, Step, 0f, abilities: abilities);
            Press(motor, Air, abilities);

            Assert.That(motor.JumpedThisStep, Is.False);
        }
    }
}
