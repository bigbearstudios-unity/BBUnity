using System.Globalization;
using NUnit.Framework;

namespace BBUnity.Localization.Tests {
    public class MessageFormatterTests {

        private MessageFormatter _formatter;

        [SetUp]
        public void SetUp() {
            _formatter = new MessageFormatter(null, CultureInfo.GetCultureInfo("en-GB"));
        }

        private string F(string message, TextArguments args = default) { return _formatter.Format(message, args); }

        [Test]
        public void Plain_text_and_null_pass_through() {
            Assert.That(F("Hello"), Is.EqualTo("Hello"));
            Assert.That(F(null), Is.EqualTo(string.Empty));
            Assert.That(F(""), Is.EqualTo(string.Empty));
        }

        [Test]
        public void Named_placeholders_are_filled_in_any_order() {
            var args = new TextArguments().With("count", 3).With("item", "goblin fangs");
            Assert.That(F("Picked up {count} {item}", args), Is.EqualTo("Picked up 3 goblin fangs"));
            Assert.That(F("{item} x{count}", args), Is.EqualTo("goblin fangs x3"));
        }

        [Test]
        public void A_missing_argument_shows_its_placeholder() {
            Assert.That(F("Hello {name}"), Is.EqualTo("Hello {name}"));
        }

        [Test]
        public void Numbers_use_the_locale() {
            var args = new TextArguments().With("n", 1234.5);
            Assert.That(F("{n}", args), Is.EqualTo("1,234.5"));
            var german = new MessageFormatter(null, CultureInfo.GetCultureInfo("de-DE"));
            Assert.That(german.Format("{n}", args), Is.EqualTo("1.234,5"));
        }

        [Test]
        public void Named_formatters_number_and_percent() {
            var args = new TextArguments().With("amount", 12345).With("chance", 0.25);
            Assert.That(F("Heals {amount:number} health, {chance:percent} of the time", args), Is.EqualTo("Heals 12,345 health, 25% of the time"));
        }

        [Test]
        public void An_unknown_formatter_falls_back_to_the_plain_value() {
            Assert.That(F("{n:nosuch}", new TextArguments().With("n", 5)), Is.EqualTo("5"));
        }

        [Test]
        public void A_registered_formatter_is_used() {
            _formatter.Register(new ShoutFormatter());
            Assert.That(F("{who:shout}", new TextArguments().With("who", "bat")), Is.EqualTo("BAT!"));
        }

        private sealed class ShoutFormatter : ITextFormatter {
            public string Name => "shout";
            public string Format(in TextArgument argument, CultureInfo culture) { return argument.Text.ToUpperInvariant() + "!"; }
        }

        [Test]
        public void Plural_chooses_one_or_other_in_english_and_fills_the_hash() {
            const string message = "{count, plural, one {# goblin fang} other {# goblin fangs}}";
            Assert.That(F(message, new TextArguments().With("count", 1)), Is.EqualTo("1 goblin fang"));
            Assert.That(F(message, new TextArguments().With("count", 0)), Is.EqualTo("0 goblin fangs"));
            Assert.That(F(message, new TextArguments().With("count", 2)), Is.EqualTo("2 goblin fangs"));
            Assert.That(F(message, new TextArguments().With("count", 1500)), Is.EqualTo("1,500 goblin fangs"));
        }

        [Test]
        public void An_exact_match_beats_the_category() {
            const string message = "{n, plural, =0 {no fangs} =1 {a single fang} one {unused} other {# fangs}}";
            Assert.That(F(message, new TextArguments().With("n", 0)), Is.EqualTo("no fangs"));
            Assert.That(F(message, new TextArguments().With("n", 1)), Is.EqualTo("a single fang"));
            Assert.That(F(message, new TextArguments().With("n", 5)), Is.EqualTo("5 fangs"));
        }

        [Test]
        public void Plural_with_a_missing_or_text_argument_uses_other() {
            const string message = "{n, plural, one {one} other {many}}";
            Assert.That(F(message), Is.EqualTo("many"));
            Assert.That(F(message, new TextArguments().With("n", "text")), Is.EqualTo("many"));
        }

        [Test]
        public void Select_chooses_by_value_and_falls_back_to_other() {
            const string message = "{target, select, male {his} female {her} other {their}} weapon";
            Assert.That(F(message, new TextArguments().With("target", "male")), Is.EqualTo("his weapon"));
            Assert.That(F(message, new TextArguments().With("target", "female")), Is.EqualTo("her weapon"));
            Assert.That(F(message, new TextArguments().With("target", "unknown")), Is.EqualTo("their weapon"));
            Assert.That(F(message), Is.EqualTo("their weapon"));
        }

        [Test]
        public void Branches_can_hold_placeholders_and_nested_choices() {
            const string message = "{n, plural, one {{who} found # fang} other {{who} found # fangs, {g, select, a {all good} other {fine}}}}";
            var args = new TextArguments().With("n", 3).With("who", "Mara").With("g", "a");
            Assert.That(F(message, args), Is.EqualTo("Mara found 3 fangs, all good"));
            Assert.That(F(message, new TextArguments().With("n", 1).With("who", "Mara")), Is.EqualTo("Mara found 1 fang"));
        }

        [Test]
        public void Backslash_escapes_braces_hash_and_backslash() {
            Assert.That(F(@"Use \{braces\} and \\"), Is.EqualTo(@"Use {braces} and \"));
            Assert.That(F("{n, plural, other {cost \\# #}}", new TextArguments().With("n", 4)), Is.EqualTo("cost # 4"));
        }

        [Test]
        public void A_hash_outside_a_plural_is_literal() {
            Assert.That(F("Item #5"), Is.EqualTo("Item #5"));
        }

        [Test]
        public void An_apostrophe_needs_no_escaping() {
            Assert.That(F("Don't {a}", new TextArguments().With("a", "stop")), Is.EqualTo("Don't stop"));
        }

        [Test]
        public void Whitespace_inside_a_placeholder_is_ignored() {
            Assert.That(F("{ n , plural , one {a} other {b} }", new TextArguments().With("n", 1)), Is.EqualTo("a"));
        }

        [TestCase("{unclosed")]
        [TestCase("closed}")]
        [TestCase("{}")]
        [TestCase("{n, plural, one {a}}")]
        [TestCase("{n, select, a {x}}")]
        [TestCase("{n, other, x {y}}")]
        [TestCase("{n, plural, one a other {b}}")]
        [TestCase("{n, plural, one {a other {b}}")]
        [TestCase("trailing \\")]
        public void A_malformed_message_is_reported_and_returned_unchanged(string message) {
            Assert.That(_formatter.Validate(message), Is.Not.Null);
            Assert.That(F(message, new TextArguments().With("n", 1)), Is.EqualTo(message));
        }

        [Test]
        public void A_well_formed_message_validates() {
            Assert.That(_formatter.Validate("{count, plural, one {# fang} other {# fangs}} for {who:number}"), Is.Null);
            Assert.That(_formatter.Validate(null), Is.Null);
        }

        [Test]
        public void More_than_the_capacity_of_arguments_is_rejected() {
            var args = new TextArguments();
            for (var i = 0; i < TextArguments.Capacity; i++) args = args.With("a" + i, i);
            Assert.Throws<System.InvalidOperationException>(() => args.With("extra", 1));
        }

        [Test]
        public void Plural_rules_come_from_the_formatter() {
            var arabicLike = new MessageFormatter(new FixedRules(PluralCategory.Few));
            Assert.That(arabicLike.Format("{n, plural, few {few} other {other}}", new TextArguments().With("n", 3)), Is.EqualTo("few"));
        }

        private sealed class FixedRules : IPluralRules {
            private readonly PluralCategory _category;
            public FixedRules(PluralCategory category) { _category = category; }
            public PluralCategory Select(double number) { return _category; }
        }
    }
}
