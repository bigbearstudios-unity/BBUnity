using System.Collections.Generic;
using System.Reflection;
using BBUnity.Identity;
using BBUnity.Support.Validation;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Composition.Tests {

    public class ContributionDefinitionTests {

        private TestContributionDefinition _asset;

        [SetUp]
        public void SetUp() { _asset = ScriptableObject.CreateInstance<TestContributionDefinition>(); _asset.name = "More Loot"; }

        [TearDown]
        public void TearDown() { Object.DestroyImmediate(_asset); }

        private void Set(string field, object value) {
            typeof(ContributionDefinition).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_asset, value);
        }

        [Test]
        public void An_asset_without_an_id_or_a_target_is_reported() {
            var issues = ((IValidatable)_asset).Validate();
            Assert.That(issues.Count, Is.GreaterThanOrEqualTo(1));
            Assert.That(issues.HasErrors(), Is.True);
        }

        [Test]
        public void A_complete_asset_validates_and_takes_its_source_from_the_id_prefix() {
            Set("_uniqueId", UniqueId.FromKey("shadowcrypt.more_loot"));
            Set("_targetKey", "base.crypt_chest");
            Assert.That(((IValidatable)_asset).Validate(), Is.Empty);
            Assert.That(_asset.Source, Is.EqualTo("shadowcrypt"));
            Assert.That(_asset.TargetId, Is.EqualTo(UniqueId.FromKey("base.crypt_chest")));
        }

        [Test]
        public void A_generated_id_means_the_base_game_source() {
            Set("_uniqueId", UniqueId.New());
            Assert.That(_asset.Source, Is.EqualTo("base"));
        }

        [Test]
        public void The_asset_merges_through_the_shared_helper() {
            Set("_uniqueId", UniqueId.FromKey("pack.loot"));
            var entries = (List<TestLootEntry>)typeof(ContributionDefinition<TestLootEntry>).GetField("_entries", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_asset);
            entries.Add(new TestLootEntry { Item = "gem", Weight = 3 });

            var result = ContributionMerger.Merge(new[] { new TestLootEntry { Item = "coin", Weight = 10 } }, new IContribution<TestLootEntry>[] { _asset }, e => e.Item);

            Assert.That(result.Entries.ConvertAll(e => e.Item), Is.EqualTo(new[] { "coin", "gem" }));
            Assert.That(result.Items[1].Source, Is.EqualTo("pack"));
        }
    }
}
