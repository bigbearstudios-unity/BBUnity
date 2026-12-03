using BBUnity.Conditions;
using BBUnity.Events;
using BBUnity.Localization;
using NUnit.Framework;

namespace BBUnity.Conditions.Tests {

    public class ConditionTests {

        private sealed class Fixed : Condition {
            private readonly bool _passes;
            private readonly string _why;
            public Fixed(bool passes, string why = null) { _passes = passes; _why = why; }
            public override ConditionResult Evaluate(ConditionContext context) {
                return _passes ? ConditionResult.Pass : ConditionResult.Fail(_why == null ? default : LocalizedText.Create(_why));
            }
        }

        private struct Ping : IGameEvent { public int Value; }

        private sealed class BigPing : EventCondition<Ping> {
            public override bool Matches(in Ping gameEvent) { return gameEvent.Value >= 10; }
        }

        private struct Pong : IGameEvent { }

        [Test]
        public void All_passes_only_when_every_condition_passes_and_reports_the_first_reason() {
            var context = new ConditionContext();
            Assert.That(new All(new Fixed(true), new Fixed(true)).Evaluate(context).Passed, Is.True);
            var failed = new All(new Fixed(true), new Fixed(false, "first"), new Fixed(false, "second")).Evaluate(context);
            Assert.That(failed.Passed, Is.False);
            Assert.That(failed.WhyNot.SourceText, Is.EqualTo("first"));
            Assert.That(new All().Evaluate(context).Passed, Is.True);
        }

        [Test]
        public void Any_passes_when_one_passes_and_an_empty_list_fails() {
            var context = new ConditionContext();
            Assert.That(new Any(new Fixed(false), new Fixed(true)).Evaluate(context).Passed, Is.True);
            var failed = new Any(new Fixed(false, "a"), new Fixed(false, "b")).Evaluate(context);
            Assert.That(failed.Passed, Is.False);
            Assert.That(failed.WhyNot.SourceText, Is.EqualTo("a"));
            Assert.That(new Any().Evaluate(context).Passed, Is.False);
        }

        [Test]
        public void Not_inverts_and_has_no_reason() {
            var context = new ConditionContext();
            Assert.That(new Not(new Fixed(true)).Evaluate(context).Passed, Is.False);
            Assert.That(new Not(new Fixed(false)).Evaluate(context).Passed, Is.True);
            Assert.That(new Not(new Fixed(true)).Evaluate(context).WhyNot.SourceText, Is.EqualTo(string.Empty));
        }

        [Test]
        public void A_result_converts_to_a_bool() {
            Assert.That((bool)ConditionResult.Pass, Is.True);
            Assert.That((bool)ConditionResult.Fail(), Is.False);
        }

        [Test]
        public void Chance_of_zero_never_passes_one_always_does_and_no_random_service_fails() {
            var context = new ConditionContext { Random = new RandomService(1) };
            for (var i = 0; i < 50; i++) {
                Assert.That(new Chance(0f).Evaluate(context).Passed, Is.False);
                Assert.That(new Chance(1f).Evaluate(context).Passed, Is.True);
            }
            Assert.That(new Chance(1f).Evaluate(new ConditionContext()).Passed, Is.False);
        }

        [Test]
        public void Chance_uses_the_seeded_stream_so_the_same_seed_repeats() {
            string Run(ulong seed) {
                var context = new ConditionContext { Random = new RandomService(seed, 1) };
                var condition = new Chance(0.5f, "Combat");
                var text = "";
                for (var i = 0; i < 30; i++) text += condition.Evaluate(context).Passed ? "1" : "0";
                return text;
            }
            Assert.That(Run(7), Is.EqualTo(Run(7)));
            Assert.That(Run(7), Is.Not.EqualTo(Run(8)));
        }

        [Test]
        public void An_event_condition_matches_by_fields_and_only_for_its_own_event_type() {
            var condition = new BigPing();
            Assert.That(condition.EventType, Is.EqualTo(typeof(Ping)));
            Assert.That(condition.Matches(new Ping { Value = 12 }), Is.True);
            Assert.That(condition.Matches(new Ping { Value = 3 }), Is.False);
            Assert.That(condition.Matches(new Pong()), Is.False);
        }

        [Test]
        public void Condition_and_event_condition_are_extension_points() {
            Assert.That(System.Attribute.IsDefined(typeof(Condition), typeof(ExtensionPointAttribute)), Is.True);
            Assert.That(System.Attribute.IsDefined(typeof(Outcome), typeof(ExtensionPointAttribute)), Is.True);
            Assert.That(System.Attribute.IsDefined(typeof(EventCondition), typeof(ExtensionPointAttribute)), Is.True);
        }
    }
}
