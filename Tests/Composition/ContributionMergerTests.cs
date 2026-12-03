using System.Collections.Generic;
using System.Linq;
using BBUnity.Identity;
using NUnit.Framework;

namespace BBUnity.Composition.Tests {

    public class ContributionMergerTests {

        private sealed class Entry {
            public string Key;
            public int Weight;
            public Entry(string key, int weight = 1) { Key = key; Weight = weight; }
            public override string ToString() { return Key + ":" + Weight; }
        }

        private sealed class Contribution : IContribution<Entry> {
            public UniqueId Id { get; set; }
            public UniqueId TargetId { get; set; }
            public string Source { get; set; }
            public int Order { get; set; }
            public ConflictPolicy Policy { get; set; }
            public IReadOnlyList<Entry> Entries { get; set; }

            public Contribution(string pack, string name, int order, ConflictPolicy policy, params Entry[] entries) {
                Id = UniqueId.FromKey(pack + "." + name);
                Source = pack;
                Order = order;
                Policy = policy;
                Entries = entries;
            }
        }

        private static string KeyOf(Entry e) { return e.Key; }

        private static string Describe(MergeResult<Entry> result) {
            return string.Join(",", result.Items.Select(i => i.Entry + "@" + i.Source));
        }

        [Test]
        public void The_base_entries_come_first_and_stay_in_order() {
            var result = ContributionMerger.Merge(new[] { new Entry("a"), new Entry("b") }, new IContribution<Entry>[0], KeyOf);
            Assert.That(Describe(result), Is.EqualTo("a:1@base,b:1@base"));
        }

        [Test]
        public void Contributions_merge_by_order_then_source_then_id_whatever_order_they_are_given_in() {
            var x = new Contribution("zeta", "x", 1, ConflictPolicy.Append, new Entry("zx"));
            var y = new Contribution("alpha", "y", 1, ConflictPolicy.Append, new Entry("ay"));
            var z1 = new Contribution("alpha", "b", 1, ConflictPolicy.Append, new Entry("ab"));
            var z0 = new Contribution("alpha", "a", 1, ConflictPolicy.Append, new Entry("aa"));
            var first = new Contribution("zeta", "first", 0, ConflictPolicy.Append, new Entry("zfirst"));

            var one = Describe(ContributionMerger.Merge(new[] { new Entry("base") }, new IContribution<Entry>[] { x, y, z1, z0, first }, KeyOf));
            var two = Describe(ContributionMerger.Merge(new[] { new Entry("base") }, new IContribution<Entry>[] { first, z0, z1, y, x }, KeyOf));

            Assert.That(one, Is.EqualTo(two));
            Assert.That(one, Is.EqualTo("base:1@base,zfirst:1@zeta,aa:1@alpha,ab:1@alpha,ay:1@alpha,zx:1@zeta"));
        }

        [Test]
        public void Append_keeps_both_entries_with_the_same_key() {
            var pack = new Contribution("pack", "more", 0, ConflictPolicy.Append, new Entry("sword", 5));
            var result = ContributionMerger.Merge(new[] { new Entry("sword", 10) }, new[] { pack }, KeyOf);
            Assert.That(Describe(result), Is.EqualTo("sword:10@base,sword:5@pack"));
            Assert.That(result.Issues, Is.Empty);
        }

        [Test]
        public void Replace_puts_the_later_entry_in_the_earlier_ones_place_and_drops_other_duplicates() {
            var first = new Contribution("pack", "a", 0, ConflictPolicy.Append, new Entry("sword", 2));
            var second = new Contribution("pack", "b", 1, ConflictPolicy.Replace, new Entry("sword", 99));
            var result = ContributionMerger.Merge(new[] { new Entry("axe"), new Entry("sword", 10) }, new IContribution<Entry>[] { first, second }, KeyOf);
            Assert.That(Describe(result), Is.EqualTo("axe:1@base,sword:99@pack"));
        }

        [Test]
        public void Error_reports_the_conflict_and_leaves_the_later_entry_out() {
            var pack = new Contribution("pack", "clash", 0, ConflictPolicy.Error, new Entry("sword", 5), new Entry("bow", 3));
            var result = ContributionMerger.Merge(new[] { new Entry("sword", 10) }, new[] { pack }, KeyOf);
            Assert.That(Describe(result), Is.EqualTo("sword:10@base,bow:3@pack"));
            Assert.That(result.Issues.Count, Is.EqualTo(1));
            Assert.That(result.Issues[0].Message, Does.Contain("sword").And.Contain("base"));
        }

        [Test]
        public void An_entry_with_no_key_never_conflicts() {
            var pack = new Contribution("pack", "plain", 0, ConflictPolicy.Error, new Entry(null), new Entry(null));
            var result = ContributionMerger.Merge(new[] { new Entry(null) }, new[] { pack }, KeyOf);
            Assert.That(result.Items.Count, Is.EqualTo(3));
            Assert.That(result.Issues, Is.Empty);
        }

        [Test]
        public void Each_policy_applies_to_its_own_contribution_only() {
            var replace = new Contribution("a", "r", 0, ConflictPolicy.Replace, new Entry("x", 2));
            var error = new Contribution("b", "e", 1, ConflictPolicy.Error, new Entry("x", 3));
            var result = ContributionMerger.Merge(new[] { new Entry("x", 1) }, new IContribution<Entry>[] { replace, error }, KeyOf);
            Assert.That(Describe(result), Is.EqualTo("x:2@a"));
            Assert.That(result.Issues.Count, Is.EqualTo(1));
        }

        [Test]
        public void Entries_remember_their_contribution() {
            var pack = new Contribution("pack", "more", 0, ConflictPolicy.Append, new Entry("bow"));
            var result = ContributionMerger.Merge(new[] { new Entry("axe") }, new[] { pack }, KeyOf);
            Assert.That(result.Items[0].ContributionId.IsValid, Is.False);
            Assert.That(result.Items[1].ContributionId, Is.EqualTo(pack.Id));
        }

        [Test]
        public void Removing_a_source_removes_its_entries_and_restores_what_it_replaced() {
            var set = new ContributionSet<Entry>(new[] { new Entry("sword", 10), new Entry("axe") }, KeyOf);
            set.Add(new Contribution("shadowcrypt", "swap", 0, ConflictPolicy.Replace, new Entry("sword", 77), new Entry("crypt_key")));
            set.Add(new Contribution("other", "more", 1, ConflictPolicy.Append, new Entry("bow")));
            Assert.That(Describe(set.Merge()), Is.EqualTo("sword:77@shadowcrypt,axe:1@base,crypt_key:1@shadowcrypt,bow:1@other"));

            Assert.That(set.RemoveSource("shadowcrypt"), Is.EqualTo(1));

            Assert.That(Describe(set.Merge()), Is.EqualTo("sword:10@base,axe:1@base,bow:1@other"));
            Assert.That(set.RemoveSource("shadowcrypt"), Is.EqualTo(0));
            Assert.That(set.ContributionCount, Is.EqualTo(1));
        }

        [Test]
        public void Adding_the_same_contribution_twice_counts_once() {
            var set = new ContributionSet<Entry>(null, KeyOf);
            var c = new Contribution("pack", "once", 0, ConflictPolicy.Append, new Entry("a"));
            set.Add(c);
            set.Add(c);
            Assert.That(set.Merge().Items.Count, Is.EqualTo(1));
        }

        [Test]
        public void The_merge_does_not_change_its_inputs_and_gives_the_same_result_each_time() {
            var baseEntries = new List<Entry> { new Entry("a") };
            var c = new Contribution("pack", "c", 0, ConflictPolicy.Replace, new Entry("a", 9));
            var one = Describe(ContributionMerger.Merge(baseEntries, new[] { c }, KeyOf));
            var two = Describe(ContributionMerger.Merge(baseEntries, new[] { c }, KeyOf));
            Assert.That(one, Is.EqualTo(two));
            Assert.That(baseEntries[0].Weight, Is.EqualTo(1));
        }

        [Test]
        public void A_missing_key_function_is_rejected() {
            Assert.Throws<System.ArgumentNullException>(() => ContributionMerger.Merge<Entry>(null, null, null));
        }
    }
}
