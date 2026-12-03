using System.Collections.Generic;
using BBUnity.Support.Validation;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Statistics.Tests {

    public class StatisticFormulaTests : StatisticTestBase {

        private sealed class Counting : StatisticFormula {

            private readonly StatisticDefinition _input;
            public int Evaluations;

            public Counting(StatisticDefinition input) { _input = input; }

            public override float Evaluate(IStatisticFormulaContext context) {
                Evaluations++;
                return context.Statistic(_input);
            }

            public override void CollectStatistics(List<StatisticDefinition> into) { into.Add(_input); }
        }

        private sealed class Context : IStatisticFormulaContext {

            private readonly Dictionary<string, float> _values = new Dictionary<string, float>();

            public Context With(string name, float value) { _values[name] = value; return this; }

            public float Statistic(StatisticDefinition definition) { return 0f; }

            public float Named(string name) { float value; return _values.TryGetValue(name, out value) ? value : 0f; }
        }

        private static float Eval(string text, Context context = null) {
            StatisticExpression expression;
            string error;
            Assert.That(StatisticExpression.TryParse(text, out expression, out error), Is.True, text + ": " + error);
            return expression.Evaluate(context ?? new Context());
        }

        // ---- the expression parser ----

        [TestCase("1 + 2", 3f)]
        [TestCase("2 + 3 * 4", 14f)]
        [TestCase("(2 + 3) * 4", 20f)]
        [TestCase("10 - 4 - 3", 3f)]
        [TestCase("100 / 5 / 2", 10f)]
        [TestCase("10 % 4", 2f)]
        [TestCase("2 ^ 3 ^ 2", 512f)]
        [TestCase("-2 ^ 2", -4f)]
        [TestCase("2 * -3", -6f)]
        [TestCase("+5", 5f)]
        [TestCase(".5 + 1.25", 1.75f)]
        [TestCase("min(4, 2, 9)", 2f)]
        [TestCase("max(4, 2, 9)", 9f)]
        [TestCase("abs(-3)", 3f)]
        [TestCase("floor(2.9) + ceil(2.1)", 5f)]
        [TestCase("round(2.5) + round(-2.5)", 0f)]
        [TestCase("sqrt(16)", 4f)]
        [TestCase("pow(2, 10)", 1024f)]
        [TestCase("clamp(15, 0, 10)", 10f)]
        [TestCase("lerp(10, 20, 0.25)", 12.5f)]
        [TestCase("lerp(10, 20, 3)", 20f)]
        [TestCase("MIN(1, 2)", 1f)]
        public void The_expression_evaluates_with_the_usual_precedence_and_functions(string text, float expected) {
            Assert.That(Eval(text), Is.EqualTo(expected).Within(1e-4f));
        }

        [TestCase("1 / 0")]
        [TestCase("5 % 0")]
        [TestCase("sqrt(-4)")]
        [TestCase("pow(0, -1)")]
        public void An_expression_never_gives_a_non_number(string text) {
            Assert.That(Eval(text), Is.EqualTo(0f));
        }

        [Test]
        public void Names_are_read_from_the_context_and_collected_once() {
            StatisticExpression expression;
            string error;
            StatisticExpression.TryParse("strength * 2 + level + strength", out expression, out error);
            var names = new List<string>();

            expression.CollectNames(names);

            Assert.That(names, Is.EqualTo(new[] { "strength", "level" }));
            Assert.That(expression.Evaluate(new Context().With("strength", 10f).With("level", 3f)), Is.EqualTo(33f));
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("2 +")]
        [TestCase("(1 + 2")]
        [TestCase("1 + * 2")]
        [TestCase("1 $ 2")]
        [TestCase("2 3")]
        [TestCase("1.2.3")]
        [TestCase("frobnicate(1)")]
        [TestCase("min(1)")]
        [TestCase("clamp(1, 2)")]
        [TestCase("abs()")]
        [TestCase("max(1, 2")]
        public void A_badly_written_expression_is_refused_with_a_reason(string text) {
            StatisticExpression expression;
            string error;

            Assert.That(StatisticExpression.TryParse(text, out expression, out error), Is.False);
            Assert.That(expression, Is.Null);
            Assert.That(error, Is.Not.Empty);
        }

        [Test]
        public void An_expression_formula_reports_its_parse_error_as_a_problem() {
            Assert.That(new ExpressionFormula("2 +").Problem, Is.Not.Null);
            Assert.That(new ExpressionFormula("2 + 2").Problem, Is.Null);
            Assert.That(new ExpressionFormula("2 +").Evaluate(new Context()), Is.EqualTo(0f));
        }

        [Test]
        public void Evaluating_an_expression_allocates_nothing() {
            StatisticExpression expression;
            string error;
            StatisticExpression.TryParse("min(strength * 2 + level, 100) / 3", out expression, out error);
            var context = new Context().With("strength", 10f).With("level", 2f);

            AllocationAssert.AssertNoAllocations(() => expression.Evaluate(context));
        }

        // ---- derived statistics on an entity ----

        [Test]
        public void A_weighted_sum_follows_its_inputs_and_modifiers_still_apply_on_top() {
            var strength = Value("Strength", 10f);
            var attack = Value("Attack", 0f);
            attack.AddTrait(new Derived(new WeightedSumFormula(5f, new WeightedSumFormula.Term(strength, 2f))));
            using (var game = TestGame.Create()) {
                var model = Model(game, strength, attack);
                Assert.That(model.Statistics.Get(attack).Value, Is.EqualTo(25f));

                model.Statistics.Get(strength).Base = 20f;
                Assert.That(model.Statistics.Get(attack).Value, Is.EqualTo(45f));

                model.Statistics.AddModifier(StatisticTarget.Of(attack), new StatisticModifier(ModifierOperation.Flat, 10f, Source("ring")));
                Assert.That(model.Statistics.Get(attack).Value, Is.EqualTo(55f));

                model.Statistics.Get(strength).Base = 30f;
                Assert.That(model.Statistics.Get(attack).Value, Is.EqualTo(75f), "the formula moved the base, the ring still adds ten");
            }
        }

        [Test]
        public void A_derived_statistic_follows_an_input_that_a_modifier_changed() {
            var strength = Value("Strength", 10f);
            var attack = Value("Attack", 0f);
            attack.AddTrait(new Derived(new WeightedSumFormula(0f, new WeightedSumFormula.Term(strength, 2f))));
            using (var game = TestGame.Create()) {
                var model = Model(game, strength, attack);

                model.Statistics.AddModifier(StatisticTarget.Of(strength), new StatisticModifier(ModifierOperation.Flat, 5f, Source("belt")));

                Assert.That(model.Statistics.Get(attack).Value, Is.EqualTo(30f));
            }
        }

        [Test]
        public void A_curve_formula_reads_one_statistic_through_a_curve() {
            var strength = Value("Strength", 5f);
            var carry = Value("CarryWeight", 0f);
            carry.AddTrait(new Derived(new CurveFormula(strength, AnimationCurve.Linear(0f, 0f, 10f, 100f))));
            using (var game = TestGame.Create()) {
                var model = Model(game, strength, carry);
                Assert.That(model.Statistics.Get(carry).Value, Is.EqualTo(50f).Within(1e-3f));

                model.Statistics.Get(strength).Base = 10f;
                Assert.That(model.Statistics.Get(carry).Value, Is.EqualTo(100f).Within(1e-3f));
            }
        }

        [Test]
        public void An_expression_reads_statistics_by_name_ignoring_case_and_spaces_and_variables_from_a_provider() {
            var strength = Value("Strength", 10f);
            var speed = Value("Move Speed", 4f);
            var power = Value("Power", 0f);
            power.AddTrait(new Derived(new ExpressionFormula("strength * 2 + movespeed + LEVEL")));
            using (var game = TestGame.Create()) {
                var model = Model(game, strength, speed, power);
                var variables = new StatisticVariables();
                variables.Set("level", 3f);

                model.Statistics.AddVariables(variables);
                Assert.That(model.Statistics.Get(power).Value, Is.EqualTo(27f));

                variables.Set("level", 4f);
                Assert.That(model.Statistics.Get(power).Value, Is.EqualTo(28f), "a variable changing re-evaluates the formula");

                model.Statistics.Get(speed).Base = 6f;
                Assert.That(model.Statistics.Get(power).Value, Is.EqualTo(30f));
            }
        }

        [Test]
        public void A_name_that_is_neither_a_statistic_nor_a_variable_reads_zero() {
            var power = Value("Power", 0f);
            power.AddTrait(new Derived(new ExpressionFormula("nothing + 7")));
            using (var game = TestGame.Create()) {
                var model = Model(game, power);

                Assert.That(model.Statistics.Get(power).Value, Is.EqualTo(7f));
            }
        }

        [Test]
        public void A_derived_statistic_can_read_another_and_the_chain_settles() {
            var strength = Value("Strength", 10f);
            var attack = Value("Attack", 0f, new Derived(new ExpressionFormula("strength * 2")));
            var damage = Value("Damage", 0f, new Derived(new ExpressionFormula("attack + 1")));
            using (var game = TestGame.Create()) {
                var model = Model(game, strength, attack, damage);
                Assert.That(model.Statistics.Get(damage).Value, Is.EqualTo(21f));

                model.Statistics.Get(strength).Base = 20f;
                Assert.That(model.Statistics.Get(damage).Value, Is.EqualTo(41f));
            }
        }

        [Test]
        public void A_formula_is_evaluated_only_when_one_of_its_inputs_changes() {
            var strength = Value("Strength", 10f);
            var luck = Value("Luck", 1f);
            var counting = new Counting(strength);
            var derived = Value("Derived", 0f, new Derived(counting));
            using (var game = TestGame.Create()) {
                var model = Model(game, strength, luck, derived);
                var afterBuild = counting.Evaluations;

                model.Statistics.Get(luck).Base = 5f;
                Assert.That(counting.Evaluations, Is.EqualTo(afterBuild), "an unrelated statistic changed");

                model.Statistics.Get(strength).Base = 12f;
                Assert.That(counting.Evaluations, Is.EqualTo(afterBuild + 1));
            }
        }

        [Test]
        public void A_resource_maximum_can_be_derived() {
            var vitality = Value("Vitality", 10f);
            var health = Resource("Health", 1f, new Derived(new ExpressionFormula("vitality * 10")));
            using (var game = TestGame.Create()) {
                var model = Model(game, vitality, health);
                Assert.That(model.Statistics.Get(health).Maximum.Value, Is.EqualTo(100f));

                model.Statistics.Get(vitality).Base = 20f;
                Assert.That(model.Statistics.Get(health).Maximum.Value, Is.EqualTo(200f));
            }
        }

        [Test]
        public void A_formula_that_reads_itself_through_another_is_rejected_and_reported_once() {
            var a = Value("A", 3f);
            var b = Value("B", 4f);
            a.AddTrait(new Derived(new WeightedSumFormula(0f, new WeightedSumFormula.Term(b, 1f))));
            b.AddTrait(new Derived(new ExpressionFormula("a + 1")));
            using (var game = TestGame.Create()) {
                var model = Model(game, a, b);

                Assert.That(model.Statistics.IsFormulaRejected(a), Is.True);
                Assert.That(model.Statistics.IsFormulaRejected(b), Is.True);
                Assert.That(model.Statistics.Get(a).Value, Is.EqualTo(3f), "it keeps its base value");
                Assert.That(model.Statistics.Get(b).Value, Is.EqualTo(4f));
                Assert.That(game.Failures.FindAll(m => m.Contains("reads itself")).Count, Is.EqualTo(2), "once for each, not again on every rebuild");
            }
        }

        [Test]
        public void A_formula_cycle_is_an_error_in_validation_and_a_formula_that_reads_itself_too() {
            var a = Value("A", 3f);
            var b = Value("B", 4f);
            a.AddTrait(new Derived(new WeightedSumFormula(0f, new WeightedSumFormula.Term(b, 1f))));
            b.AddTrait(new Derived(new WeightedSumFormula(0f, new WeightedSumFormula.Term(a, 1f))));
            var self = Value("Self", 1f);
            self.AddTrait(new Derived(new WeightedSumFormula(0f, new WeightedSumFormula.Term(self, 1f))));
            var issues = new List<ValidationIssue>();

            a.Validate(issues);
            self.Validate(issues);

            Assert.That(issues.Exists(i => i.Severity == ValidationSeverity.Error && i.Message.Contains("A -> B -> A")), Is.True);
            Assert.That(issues.Exists(i => i.Severity == ValidationSeverity.Error && i.Message.Contains("Self -> Self")), Is.True);
        }

        [Test]
        public void The_graph_finds_a_cycle_made_of_expression_names_given_the_known_statistics() {
            var a = Value("Alpha", 0f, new Derived(new ExpressionFormula("beta + 1")));
            var b = Value("Beta", 0f, new Derived(new ExpressionFormula("alpha * 2")));
            var c = Value("Gamma", 0f, new Derived(new ExpressionFormula("alpha")));

            Assert.That(StatisticFormulaGraph.FindCycle(a, new StatisticDefinition[] { a, b, c }), Is.Not.Null);
            Assert.That(StatisticFormulaGraph.FindCycle(c, new StatisticDefinition[] { a, b, c }), Is.Null, "Gamma reads the cycle but is not part of it");
            Assert.That(StatisticFormulaGraph.FindCycle(a, null), Is.Null, "names mean nothing without the statistics they name");
        }

        [Test]
        public void Validation_reports_a_missing_formula_and_a_formula_that_does_not_parse() {
            var empty = Value("Empty", 0f, new Derived());
            var broken = Value("Broken", 0f, new Derived(new ExpressionFormula("2 +")));
            var issues = new List<ValidationIssue>();

            empty.Validate(issues);
            broken.Validate(issues);

            Assert.That(issues.Exists(i => i.Message.Contains("'Empty'") && i.Message.Contains("no formula")), Is.True);
            Assert.That(issues.Exists(i => i.Severity == ValidationSeverity.Error && i.Message.Contains("The formula of 'Broken'")), Is.True);
        }

        [Test]
        public void Statistic_names_ignore_case_and_spaces() {
            Assert.That(StatisticFormulaGraph.NameKey("Move Speed"), Is.EqualTo("movespeed"));
            Assert.That(StatisticFormulaGraph.NameKey(null), Is.EqualTo(string.Empty));
        }
    }
}
