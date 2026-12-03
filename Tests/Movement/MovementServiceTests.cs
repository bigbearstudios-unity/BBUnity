using System.Collections.Generic;
using BBUnity.Movement;
using BBUnity.TestSupport;
using NUnit.Framework;

namespace BBUnity.Tests.Movement {

    public class MovementServiceTests {

        private sealed class Mover : IMover {
            private readonly string _name;
            private readonly List<string> _log;
            public Mover(string name, List<string> log) { _name = name; _log = log; }
            public void StepMovement(float delta) { _log.Add(_name + " " + delta.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)); }
        }

        [Test]
        public void A_fixed_tick_steps_platforms_then_bodies_then_resolve() {
            using (var game = TestGame.Create()) {
                var log = new List<string>();
                var body = new Mover("body", log);
                game.Session.Movement.Register(new Mover("resolve", log), MovementStage.Resolve);
                game.Session.Movement.Register(body);
                game.Session.Movement.Register(new Mover("platform", log), MovementStage.Platforms);

                game.Session.Ticks.RunFixedTick();
                Assert.That(log, Is.EqualTo(new[] { "platform 0.02", "body 0.02", "resolve 0.02" }));

                log.Clear();
                game.Session.Movement.Unregister(body);
                game.Session.Ticks.RunFixedTick();
                Assert.That(log, Is.EqualTo(new[] { "platform 0.02", "resolve 0.02" }));
            }
        }
    }
}
