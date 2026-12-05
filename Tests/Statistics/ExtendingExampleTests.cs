using System;
using System.Collections.Generic;
using System.Linq;
using BBUnity.Support.Validation;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Statistics.Tests {

    /// <summary>
    /// The worked example of "Extending BBUnity" (Documentation/Extending.md), as a test, so the page cannot go stale. If this
    /// stops compiling or passing, change the page to match.
    /// </summary>
    public class ExtendingExampleTests : StatisticTestBase {

        // ---- the example: a drain that wears a resource down smoothly, not in steps ----

        // 1. The data class: settings only. It derives from the family's base and says how to make its instance.
        [Serializable, System.ComponentModel.DisplayName("Drain")]
        public sealed class DrainEffector : ResourceEffector {

            [SerializeField, Tooltip("Points lost per second of game time.")]
            private float _perSecond = 1f;

            public DrainEffector() { }

            public DrainEffector(float perSecond) { _perSecond = perSecond; }

            public float PerSecond => _perSecond;

            protected override ResourceEffectorInstance Create(ResourceStatistic resource) {
                return new Instance(this, resource);
            }

            // 2. Say what is wrong with the settings; the base class already checks the shape of the class.
            public override void Validate(BBUnity.Composition.ItemValidationContext context, List<ValidationIssue> issues) {
                if (_perSecond <= 0f) issues.Add(ValidationIssue.Error("The drain on '" + context.OwnerName + "' must lose more than zero per second.", context.Owner));
            }

            // 3. The instance class: the logic and anything that changes while the game runs.
            private sealed class Instance : ResourceEffectorInstance {

                private readonly DrainEffector _data;

                public Instance(DrainEffector data, ResourceStatistic resource) : base(resource) { _data = data; }

                public override void Tick(float deltaTime) {
                    Resource.Change(-_data._perSecond * deltaTime, StatisticChangeKind.Effect);
                }
            }
        }

        // ---- the test ----

        [Test]
        public void The_example_drain_wears_the_resource_down_with_game_time() {
            var health = Resource("Health", 100f, new Regenerating(new DrainEffector(10f)));
            using (var game = TestGame.Create()) {
                var model = Model(game, health);

                game.Advance(2.05f);

                Assert.That(model.Statistics.Get(health).Current, Is.EqualTo(79.4f).Within(0.01f), "103 ticks of 0.02 cover 2.05 seconds");
            }
        }

        [Test]
        public void The_example_reports_a_bad_setting_through_the_definition_and_needs_nothing_else() {
            var health = Resource("Health", 100f, new Regenerating(new DrainEffector(0f)));

            var issues = ((IValidatable)health).Validate();

            Assert.That(issues.Single(i => i.Severity == ValidationSeverity.Error).Message, Does.Contain("more than zero"));
        }

        [Test]
        public void The_example_is_picked_up_like_a_built_in_effector() {
            var health = Resource("Health", 100f, new Regenerating(new DrainEffector(1f)));

            var effector = health.Get<Regenerating>().Effectors.Single();

            Assert.That(effector.Id.IsValid, Is.True, "the definition gave it an id when it was added");
            Assert.That(((IValidatable)health).Validate(), Is.Empty);
        }
    }
}
