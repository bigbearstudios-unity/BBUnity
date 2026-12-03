using System.CodeDom.Compiler;
using System.Collections.Generic;
using BBUnity.Editor.Statistics;
using NUnit.Framework;

namespace BBUnity.Editor.Statistics.Tests {

    // Stands in for a game's own type with the name the developer wanted.
    public class Statistics { }

    [GeneratedCode("BBUnity", "1")]
    public class PreviouslyGenerated { }

    public class StatisticsClassGeneratorTests {

        private static List<StatisticsClassWriter.Member> Members(params string[] names) {
            var list = new List<StatisticsClassWriter.Member>();
            foreach (var name in names) list.Add(new StatisticsClassWriter.Member(name, "ResourceStatisticDefinition", "id-" + name));
            return list;
        }

        private static StatisticsClassGenerator.Result Check(string className, string classNamespace) {
            var result = new StatisticsClassGenerator.Result();
            StatisticsClassGenerator.CheckClashes(className, classNamespace, new[] { typeof(StatisticsClassGeneratorTests).Assembly }, result);
            return result;
        }

        // ---- names ----

        [TestCase("Statistics", true)]
        [TestCase("Stats2", true)]
        [TestCase("_hidden", true)]
        [TestCase("2Stats", false)]
        [TestCase("class", false)]
        [TestCase("Has Space", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void A_class_name_must_be_an_identifier_and_not_a_keyword(string name, bool valid) {
            Assert.That(StatisticsClassWriter.IsValidIdentifier(name), Is.EqualTo(valid));
        }

        [Test]
        public void A_namespace_is_checked_segment_by_segment_and_may_be_empty() {
            Assert.That(StatisticsClassWriter.ValidateNames("Statistics", ""), Is.Empty);
            Assert.That(StatisticsClassWriter.ValidateNames("Statistics", "VampireEmpire.Game"), Is.Empty);
            Assert.That(StatisticsClassWriter.ValidateNames("Statistics", "VampireEmpire..Game"), Is.Not.Empty);
            Assert.That(StatisticsClassWriter.ValidateNames("Statistics", "Game.namespace"), Is.Not.Empty);
        }

        [TestCase("Health", "Health")]
        [TestCase("off balance", "OffBalance")]
        [TestCase("Poise-Immune", "PoiseImmune")]
        [TestCase("1st Strike", "_1stStrike")]
        [TestCase("class", "Class")]
        [TestCase("!!!", "Unnamed")]
        public void An_asset_name_becomes_a_property_name(string asset, string expected) {
            Assert.That(StatisticsClassWriter.ToIdentifier(asset), Is.EqualTo(expected));
        }

        // ---- the written class ----

        [Test]
        public void The_class_has_a_property_per_statistic_sorted_by_name_and_looked_up_by_id() {
            var source = StatisticsClassWriter.Write("Statistics", "", Members("Mana", "Health"), Members());

            Assert.That(source, Does.Contain("public static class Statistics {"));
            Assert.That(source, Does.Contain("public static ResourceStatisticDefinition Health => Find<ResourceStatisticDefinition>(\"id-Health\");"));
            Assert.That(source.IndexOf("Health =>"), Is.LessThan(source.IndexOf("Mana =>")));
            Assert.That(source, Does.Not.Contain("namespace "));
        }

        [Test]
        public void The_tags_go_in_a_nested_class_and_a_namespace_wraps_the_class() {
            var tags = new List<StatisticsClassWriter.Member> { new StatisticsClassWriter.Member("Flinched", "TagDefinition", "tag-flinched") };

            var source = StatisticsClassWriter.Write("Stats", "VampireEmpire", Members("Health"), tags);

            Assert.That(source, Does.Contain("namespace VampireEmpire {"));
            Assert.That(source, Does.Contain("public static class Stats {"));
            Assert.That(source, Does.Contain("public static class Tags {"));
            Assert.That(source, Does.Contain("public static TagDefinition Flinched => Find<TagDefinition>(\"tag-flinched\");"));
        }

        [Test]
        public void A_name_the_class_already_uses_or_two_assets_share_gets_a_number() {
            var source = StatisticsClassWriter.Write("Stats", "", Members("Tags", "Find", "Stats", "Armor", "armor"), Members());

            Assert.That(source, Does.Contain(" Tags2 =>"));
            Assert.That(source, Does.Contain(" Find2 =>"));
            Assert.That(source, Does.Contain(" Stats2 =>"));
            Assert.That(source, Does.Contain(" Armor =>"));
            Assert.That(source, Does.Contain(" Armor2 =>"));
        }

        [Test]
        public void The_same_input_gives_the_same_text() {
            Assert.That(StatisticsClassWriter.Write("Statistics", "Game", Members("A", "B"), Members("T")),
                Is.EqualTo(StatisticsClassWriter.Write("Statistics", "Game", Members("A", "B"), Members("T"))));
        }

        // ---- clashes ----

        [Test]
        public void A_name_that_is_already_a_type_is_refused() {
            var result = Check("Statistics", "BBUnity.Editor.Statistics.Tests");

            Assert.That(result.Errors, Has.Count.EqualTo(1));
            Assert.That(result.Errors[0], Does.Contain("already exists"));
        }

        [Test]
        public void A_name_that_is_already_a_namespace_is_refused() {
            var result = Check("Tests", "BBUnity.Editor.Statistics");

            Assert.That(result.Errors, Has.Count.EqualTo(1));
            Assert.That(result.Errors[0], Does.Contain("is a namespace"));
        }

        [Test]
        public void The_class_an_earlier_generation_wrote_is_not_a_clash() {
            var result = Check("PreviouslyGenerated", "BBUnity.Editor.Statistics.Tests");

            Assert.That(result.Errors, Is.Empty);
        }

        [Test]
        public void The_same_name_in_another_namespace_is_a_warning_not_an_error() {
            var result = Check("Statistics", "VampireEmpire");

            Assert.That(result.Errors, Is.Empty);
            Assert.That(result.Warnings, Has.Count.EqualTo(1));
            Assert.That(result.Warnings[0], Does.Contain("also called 'Statistics'"));
        }

        [Test]
        public void A_name_nobody_else_uses_is_clean() {
            var result = Check("PlayerStats", "VampireEmpire");

            Assert.That(result.Errors, Is.Empty);
            Assert.That(result.Warnings, Is.Empty);
        }
    }
}
