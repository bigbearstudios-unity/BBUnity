using System.Collections.Generic;
using BBUnity.Diagnostics;
using BBUnity.Diagnostics.Console;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Tests {

    public class ConsoleViewTests {

        private ConsoleIgnoreRules _rules;

        [TearDown]
        public void TearDown() {
            if (_rules != null) Object.DestroyImmediate(_rules);
            _rules = null;
        }

        private static long _id;

        private static ConsoleEntry Entry(string channel, LogLevel level, string message, string stack = "") {
            return new ConsoleEntry(++_id, _id, channel, level, message, stack, ConsoleSource.BBLog, false, default);
        }

        private ConsoleIgnoreRules Rules(params IgnoreRule[] rules) {
            _rules = ScriptableObject.CreateInstance<ConsoleIgnoreRules>();
            foreach (var rule in rules) _rules.Add(rule);
            return _rules;
        }

        private static List<ConsoleRow> Build(IReadOnlyList<ConsoleEntry> entries, ConsoleFilter filter = null, ConsoleIgnoreRules rules = null, bool showIgnored = false, bool collapse = false) {
            var rows = new List<ConsoleRow>();
            ConsoleView.Build(entries, filter, rules, showIgnored, collapse, rows);
            return rows;
        }

        // ---- Filter -----------------------------------------------------------------------------------------------

        [Test]
        public void The_filter_hides_levels_and_channels_the_user_switched_off() {
            var entries = new[] {
                Entry("AI", LogLevel.Info, "a"),
                Entry("AI", LogLevel.Warning, "b"),
                Entry("Combat", LogLevel.Error, "c"),
                Entry("Combat", LogLevel.Fatal, "d"),
            };
            var filter = new ConsoleFilter { ShowInfo = false };
            filter.HiddenChannels.Add("combat");

            var rows = Build(entries, filter);

            Assert.That(rows.Count, Is.EqualTo(1));
            Assert.That(rows[0].Entry.Message, Is.EqualTo("b"));
        }

        [Test]
        public void The_search_matches_message_or_channel_ignoring_case_and_a_regex_can_be_used() {
            var entries = new[] { Entry("Content", LogLevel.Warning, "could not load 'missing'"), Entry("AI", LogLevel.Info, "chasing player 7") };

            Assert.That(Build(entries, new ConsoleFilter { Search = "MISSING" }).Count, Is.EqualTo(1));
            Assert.That(Build(entries, new ConsoleFilter { Search = "ai" }).Count, Is.EqualTo(1));
            Assert.That(Build(entries, new ConsoleFilter { Search = @"player \d", UseRegex = true }).Count, Is.EqualTo(1));
            Assert.That(Build(entries, new ConsoleFilter { Search = @"player \d", UseRegex = false }).Count, Is.EqualTo(0));
        }

        [Test]
        public void An_invalid_regex_is_reported_and_hides_nothing() {
            var entries = new[] { Entry("AI", LogLevel.Info, "a"), Entry("AI", LogLevel.Info, "b") };
            var filter = new ConsoleFilter { Search = "(", UseRegex = true };

            Assert.That(filter.SearchIsInvalid, Is.True);
            Assert.That(Build(entries, filter).Count, Is.EqualTo(2));
        }

        // ---- Ignore rules -----------------------------------------------------------------------------------------

        [Test]
        public void An_ignored_line_is_left_out_unless_ignored_lines_are_shown_and_then_it_is_flagged() {
            var entries = new[] { Entry("AI", LogLevel.Info, "noisy"), Entry("Combat", LogLevel.Info, "useful") };
            var rules = Rules(IgnoreRule.ForChannel("ai"));

            var hidden = Build(entries, null, rules);
            var shown = Build(entries, null, rules, showIgnored: true);

            Assert.That(hidden.Count, Is.EqualTo(1));
            Assert.That(hidden[0].Entry.Message, Is.EqualTo("useful"));
            Assert.That(shown.Count, Is.EqualTo(2));
            Assert.That(shown[0].Ignored, Is.True);
            Assert.That(shown[1].Ignored, Is.False);
        }

        [Test]
        public void A_channel_at_level_rule_ignores_that_level_and_below_only() {
            var rule = IgnoreRule.ForChannelAtLevel("AI", LogLevel.Info);

            Assert.That(rule.Matches(Entry("AI", LogLevel.Trace, "x")), Is.True);
            Assert.That(rule.Matches(Entry("AI", LogLevel.Info, "x")), Is.True);
            Assert.That(rule.Matches(Entry("AI", LogLevel.Warning, "x")), Is.False);
            Assert.That(rule.Matches(Entry("Combat", LogLevel.Info, "x")), Is.False);
        }

        [Test]
        public void A_pattern_rule_matches_text_or_regex_optionally_on_one_channel() {
            var text = IgnoreRule.ForText("no such key");
            var onChannel = IgnoreRule.ForText("no such key", "Content");
            var regex = new IgnoreRule { Kind = IgnoreRuleKind.Pattern, Pattern = @"^could not load '.+'$", IsRegex = true };

            Assert.That(text.Matches(Entry("Content", LogLevel.Warning, "failed: NO SUCH KEY")), Is.True);
            Assert.That(onChannel.Matches(Entry("Other", LogLevel.Warning, "no such key")), Is.False);
            Assert.That(onChannel.Matches(Entry("Content", LogLevel.Warning, "no such key")), Is.True);
            Assert.That(regex.Matches(Entry("Content", LogLevel.Warning, "could not load 'missing'")), Is.True);
            Assert.That(regex.Matches(Entry("Content", LogLevel.Warning, "could not load")), Is.False);
        }

        [Test]
        public void A_disabled_rule_an_empty_pattern_and_a_broken_regex_match_nothing() {
            var disabled = IgnoreRule.ForChannel("AI");
            disabled.Enabled = false;
            var empty = IgnoreRule.ForText(string.Empty);
            var broken = new IgnoreRule { Kind = IgnoreRuleKind.Pattern, Pattern = "(", IsRegex = true };
            var entry = Entry("AI", LogLevel.Info, "(");

            Assert.That(disabled.Matches(entry), Is.False);
            Assert.That(empty.Matches(entry), Is.False);
            Assert.That(broken.Matches(entry), Is.False);
        }

        [Test]
        public void Adding_or_removing_a_rule_moves_the_revision_so_a_window_filters_again() {
            var rules = Rules();
            var before = ConsoleIgnoreRules.Revision;
            var rule = IgnoreRule.ForChannel("AI");
            rules.Add(rule);
            var afterAdd = ConsoleIgnoreRules.Revision;
            rules.Remove(rule);

            Assert.That(afterAdd, Is.GreaterThan(before));
            Assert.That(ConsoleIgnoreRules.Revision, Is.GreaterThan(afterAdd));
        }

        // ---- Collapse ---------------------------------------------------------------------------------------------

        [Test]
        public void Collapsing_merges_identical_lines_into_the_first_with_a_count() {
            var entries = new[] {
                Entry("AI", LogLevel.Info, "same"),
                Entry("AI", LogLevel.Info, "other"),
                Entry("AI", LogLevel.Info, "same"),
                Entry("AI", LogLevel.Warning, "same"),
                Entry("AI", LogLevel.Info, "same"),
            };

            var rows = Build(entries, collapse: true);

            Assert.That(rows.Count, Is.EqualTo(3));
            Assert.That(rows[0].Count, Is.EqualTo(3));
            Assert.That(rows[1].Count, Is.EqualTo(1));
            Assert.That(rows[2].Entry.Level, Is.EqualTo(LogLevel.Warning));
        }

        [Test]
        public void Expanding_collapsed_rows_gives_a_formatter_every_line_again() {
            var entries = new[] { Entry("AI", LogLevel.Info, "same"), Entry("AI", LogLevel.Info, "same") };
            var rows = Build(entries, collapse: true);

            Assert.That(ConsoleView.Expand(rows).Count, Is.EqualTo(2));
        }

        [Test]
        public void Channels_lists_each_channel_once_sorted() {
            var entries = new[] { Entry("Combat", LogLevel.Info, "x"), Entry("AI", LogLevel.Info, "x"), Entry("combat", LogLevel.Info, "y") };

            Assert.That(ConsoleView.Channels(entries), Is.EqualTo(new[] { "AI", "Combat" }));
        }
    }
}
