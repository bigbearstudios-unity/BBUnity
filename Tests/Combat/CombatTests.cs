using NUnit.Framework;

using UnityEngine;

using System.Collections.Generic;
using System.Linq;

using BBUnity.Combat.HitEffects;
using BBUnity.Tags;

namespace BBUnity.Combat.Tests {
    public class CombatTests {

        private GameObject _object;

        [SetUp]
        public void SetUp() {
            _object = new GameObject("Combatant");
        }

        [TearDown]
        public void TearDown() {
            Object.DestroyImmediate(_object);
        }

        // --- Tags ---

        [Test]
        public void HitInfo_HasTag_OnlyForTagsItCarries() {
            var carried = ScriptableObject.CreateInstance<TagDefinition>();
            var other = ScriptableObject.CreateInstance<TagDefinition>();

            var hit = new HitInfo(new List<StatisticDamage>(), new List<TagDefinition> { carried });

            Assert.IsTrue(hit.HasTag(carried));
            Assert.IsFalse(hit.HasTag(other));
            Assert.IsFalse(hit.HasTag(null));
        }

        [Test]
        public void HitInfo_WithoutTags_HasNone() {
            var hit = new HitInfo(new List<StatisticDamage>());

            Assert.AreEqual(0, hit.Tags.Count);
        }

        // --- Hit effect tables ---

        private static HitEffectRule Rule(List<TagDefinition> attackTags, List<TagDefinition> receiverTags) {
            var rule = new HitEffectRule();
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(HitEffectRule).GetField("_attack", flags).SetValue(rule, TagQuery.MustHave(attackTags.ToArray()));
            typeof(HitEffectRule).GetField("_receiver", flags).SetValue(rule, TagQuery.MustHave(receiverTags.ToArray()));
            return rule;
        }

        private static HitEffectTable Table(params HitEffectRule[] rules) {
            var table = new HitEffectTable();
            var field = typeof(HitEffectTable).GetField("_rules", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            field.SetValue(table, new List<HitEffectRule>(rules));
            return table;
        }

        [Test]
        public void HitEffectTable_MostSpecificMatchingRuleWins() {
            var fire = ScriptableObject.CreateInstance<TagDefinition>();
            var foliage = ScriptableObject.CreateInstance<TagDefinition>();

            HitEffectRule fallback = Rule(new List<TagDefinition>(), new List<TagDefinition>());
            HitEffectRule burning = Rule(new List<TagDefinition> { fire }, new List<TagDefinition>());
            HitEffectRule burningBush = Rule(new List<TagDefinition> { fire }, new List<TagDefinition> { foliage });
            HitEffectTable table = Table(fallback, burning, burningBush);

            Assert.AreSame(burningBush, table.Resolve(new List<TagDefinition> { fire }, new List<TagDefinition> { foliage }));
            Assert.AreSame(burning, table.Resolve(new List<TagDefinition> { fire }, new List<TagDefinition>()));
            Assert.AreSame(fallback, table.Resolve(new List<TagDefinition>(), new List<TagDefinition> { foliage }));
        }

        [Test]
        public void HitEffectTable_NoMatchingRule_ReturnsNull() {
            var fire = ScriptableObject.CreateInstance<TagDefinition>();

            HitEffectTable table = Table(Rule(new List<TagDefinition> { fire }, new List<TagDefinition>()));

            Assert.IsNull(table.Resolve(new List<TagDefinition>(), new List<TagDefinition>()));
        }
    }
}
