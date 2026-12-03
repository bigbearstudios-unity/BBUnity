using BBUnity.Identity;
using BBUnity.Movement;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Tests.Movement {

    /// <summary>The platforming maths with the world described by hand: no physics, a fixed step of 20 ms.</summary>
    public class PlatformingMotorTests {

        private const float Step = 0.02f;

        private static MovementNumbers Numbers() {
            var numbers = MovementNumbers.Default;
            numbers.TopSpeed = 6f;
            numbers.Acceleration = 100f;
            numbers.GroundedDeceleration = 60f;
            numbers.JumpSpeed = 11f;
            numbers.Gravity = 25f;
            numbers.MaximumFallSpeed = 22.5f;
            numbers.EarlyReleaseGravityMultiplier = 1.7f;
            return numbers;
        }

        private static MovementContacts Floor() {
            return new MovementContacts { Ground = true, GroundNormal = Vector2.up };
        }

        private static MovementContacts Air() {
            return new MovementContacts { GroundNormal = Vector2.up };
        }

        private static Vector2 Run(PlatformingMotor motor, MovementContacts contacts, int steps = 1, MovementNumbers? numbers = null) {
            var velocity = Vector2.zero;
            for (var i = 0; i < steps; i++) velocity = motor.Step(numbers ?? Numbers(), contacts, Step, 0f);
            return velocity;
        }

        [Test]
        public void Running_accelerates_to_the_top_speed_and_stops_on_release() {
            var motor = new PlatformingMotor();
            motor.SetInput(0.3f, false, false, true);

            Assert.That(Run(motor, Floor()).x, Is.EqualTo(2f).Within(0.0001f), "one step of 100 per second squared; the input snaps to full");
            Assert.That(Run(motor, Floor(), 10).x, Is.EqualTo(6f));

            motor.SetInput(0f, false, false, true);
            Assert.That(Run(motor, Floor()).x, Is.EqualTo(4.8f).Within(0.0001f));
        }

        [Test]
        public void A_jump_leaves_the_ground_at_the_jump_speed_less_one_step_of_gravity() {
            var motor = new PlatformingMotor();
            motor.SetInput(0f, true, true, true);

            var velocity = Run(motor, Floor());

            Assert.That(motor.JumpedThisStep, Is.True);
            Assert.That(velocity.y, Is.EqualTo(10.5f).Within(0.0001f));
        }

        [Test]
        public void Releasing_the_button_while_rising_cuts_the_jump_short_for_good() {
            var motor = new PlatformingMotor();
            motor.SetInput(0f, true, true, true);
            Run(motor, Floor());

            motor.SetInput(0f, false, false, true);
            Assert.That(Run(motor, Air()).y, Is.EqualTo(10.5f - 25f * 1.7f * Step).Within(0.0001f));

            motor.SetInput(0f, false, true, true);
            Assert.That(Run(motor, Air()).y, Is.EqualTo(10.5f - 2f * 25f * 1.7f * Step).Within(0.0001f), "holding again does not hand the height back");
        }

        [TestCase(4, true)]
        [TestCase(6, false)]
        public void A_jump_just_after_walking_off_a_ledge_is_honored_for_the_coyote_time(int stepsInAir, bool jumps) {
            var motor = new PlatformingMotor();
            Run(motor, Floor(), 2);
            Run(motor, Air(), stepsInAir);

            motor.SetInput(0f, true, true, true);
            Run(motor, Air());

            Assert.That(motor.JumpedThisStep, Is.EqualTo(jumps));
        }

        [Test]
        public void A_press_that_cannot_jump_is_spent_and_does_not_fire_on_landing() {
            var motor = new PlatformingMotor();
            Run(motor, Air(), 10);
            motor.SetInput(0f, true, true, true);
            Run(motor, Air());

            motor.SetInput(0f, false, true, true);
            Run(motor, Floor(), 3);

            Assert.That(motor.Velocity.y, Is.LessThan(1f));
        }

        [Test]
        public void Landing_reports_the_speed_of_the_fall() {
            var motor = new PlatformingMotor();
            var fall = -Run(motor, Air(), 10).y;

            Run(motor, Floor());

            Assert.That(motor.LandingSpeed, Is.EqualTo(fall).Within(0.0001f));
            Assert.That(motor.State.HasLanded, Is.True);
        }

        [Test]
        public void Speed_along_a_slope_follows_its_surface() {
            var motor = new PlatformingMotor();
            var slope = new MovementContacts { Ground = true, GroundNormal = new Vector2(-1f, 1f).normalized };
            motor.SetInput(1f, false, false, true);

            var velocity = Run(motor, slope, 10);

            Assert.That(velocity.x, Is.EqualTo(velocity.y).Within(0.0001f));
            Assert.That(velocity.y, Is.GreaterThan(0f));
        }

        [Test]
        public void Permissions_stop_input_without_stopping_gravity() {
            var motor = new PlatformingMotor();
            motor.SetInput(1f, true, true, true);

            var velocity = motor.Step(Numbers(), Floor(), Step, 0f, allowHorizontal: false, allowJump: false);

            Assert.That(velocity.x, Is.EqualTo(0f));
            Assert.That(motor.JumpedThisStep, Is.False);
        }

        [Test]
        public void An_impulse_moves_the_body_exactly_its_displacement() {
            var motor = new PlatformingMotor();
            var run = new ImpulseRun();
            run.Start(new Impulse(new Vector2(3f, 1f), 0.25f));

            var travelled = Vector2.zero;
            while (run.IsActive) travelled += motor.StepForced(Numbers(), Air(), Step, run.Step(Step)) * Step;

            Assert.That(travelled.x, Is.EqualTo(3f).Within(0.001f));
            Assert.That(travelled.y, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void Modifiers_multiply_stack_and_leave_with_their_owner_or_their_time() {
            var modifiers = new MovementModifiers();
            var slow = UniqueId.FromKey("test.slow");
            var root = UniqueId.FromKey("test.root");
            modifiers.Add(slow, new MovementModifier { Speed = 0.5f, ExtraVelocity = new Vector2(1f, 0f) });
            modifiers.Add(root, new MovementModifier { Speed = 0.5f, Locks = MovementPermissions.Jump }, 0.1f);

            Assert.That(modifiers.Apply(Numbers()).TopSpeed, Is.EqualTo(1.5f));
            Assert.That(modifiers.Locks, Is.EqualTo(MovementPermissions.Jump));

            modifiers.Step(0.2f);
            Assert.That(modifiers.Apply(Numbers()).TopSpeed, Is.EqualTo(3f));
            Assert.That(modifiers.Locks, Is.EqualTo(MovementPermissions.None));

            modifiers.Remove(slow);
            Assert.That(modifiers.ExtraVelocity, Is.EqualTo(Vector2.zero));
            Assert.That(modifiers.Count, Is.EqualTo(0));
        }
    }
}
