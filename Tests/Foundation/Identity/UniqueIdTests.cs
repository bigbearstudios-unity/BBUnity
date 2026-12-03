using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

using BBUnity.Identity;
using BBUnity.TestSupport;

namespace BBUnity.Identity.Tests {
    public class UniqueIdTests {

        [Serializable]
        private class Holder {
            public UniqueId Id;
        }

        private static UniqueId Parent() {
            return UniqueId.FromKey("base", "dracula");
        }

        // ----- Forms and equality -----

        [Test]
        public void Default_IsNotValid() {
            UniqueId id = default(UniqueId);
            Assert.IsFalse(id.IsValid);
            Assert.AreEqual(UniqueIdKind.None, id.Kind);
            Assert.AreEqual(default(UniqueId), id);
        }

        [Test]
        public void New_GivesDistinctGuidIds() {
            UniqueId a = UniqueId.New();
            UniqueId b = UniqueId.New();
            Assert.AreEqual(UniqueIdKind.Saved, a.Kind);
            Assert.IsTrue(a.IsGenerated);
            Assert.AreNotEqual(a, b);
        }

        [Test]
        public void Saved_EqualityFollowsTheText() {
            Assert.AreEqual(UniqueId.FromKey("Boss_Dracula"), UniqueId.FromKey("Boss_Dracula"));
            Assert.AreNotEqual(UniqueId.FromKey("Boss_Dracula"), UniqueId.FromKey("Boss_Alucard"));
            Assert.IsTrue(UniqueId.FromKey("a") == UniqueId.FromKey("a"));
            Assert.IsTrue(UniqueId.FromKey("a") != UniqueId.FromKey("b"));
        }

        [Test]
        public void Saved_HashIsTheStableHashOfTheText() {
            Assert.AreEqual(StableHash.Hash("Boss_Dracula"), UniqueId.FromKey("Boss_Dracula").Hash);
        }

        [Test]
        public void GetHashCode_IsEqualForEqualIds() {
            Assert.AreEqual(UniqueId.FromKey("x").GetHashCode(), UniqueId.FromKey("x").GetHashCode());
        }

        [Test]
        public void RuntimeOnly_EqualsItselfByValue() {
            Assert.AreEqual(UniqueId.RuntimeOnly(7), UniqueId.RuntimeOnly(7));
            Assert.AreNotEqual(UniqueId.RuntimeOnly(7), UniqueId.RuntimeOnly(8));
            Assert.IsFalse(UniqueId.RuntimeOnly(7).IsPersistent);
        }

        [Test]
        public void IdsWorkAsDictionaryKeys() {
            var map = new Dictionary<UniqueId, int> {
                { UniqueId.FromKey("a"), 1 },
                { UniqueId.Derive(Parent(), "drop", 0), 2 },
                { UniqueId.RuntimeOnly(3), 3 },
            };
            Assert.AreEqual(1, map[UniqueId.FromKey("a")]);
            Assert.AreEqual(2, map[UniqueId.Derive(Parent(), "drop", 0)]);
            Assert.AreEqual(3, map[UniqueId.RuntimeOnly(3)]);
        }

        [Test]
        public void RuntimeOnly_NeverEqualsASavedIdWithTheSameValue() {
            UniqueId saved = UniqueId.FromKey("thing");
            Assert.AreNotEqual(saved, UniqueId.RuntimeOnly(saved.Hash));
            Assert.AreNotEqual(default(UniqueId), UniqueId.RuntimeOnly(0));
        }

        [Test]
        public void FromKey_RejectsEmptyKeysAndTheDerivationCharacters() {
            Assert.Throws<ArgumentException>(() => UniqueId.FromKey(""));
            Assert.Throws<ArgumentException>(() => UniqueId.FromKey(null));
            Assert.Throws<ArgumentException>(() => UniqueId.FromKey("a/b"));
            Assert.Throws<ArgumentException>(() => UniqueId.FromKey("a#1"));
        }

        // ----- Derivation -----

        [Test]
        public void Derive_WritesParentSlashKeyHashCounter() {
            UniqueId id = UniqueId.Derive(Parent(), "drop", 3);
            Assert.AreEqual(UniqueIdKind.Saved, id.Kind);
            Assert.AreEqual("base.dracula/drop#3", id.Text);
            Assert.AreEqual(StableHash.Hash("base.dracula/drop#3"), id.Hash);
        }

        [Test]
        public void Derive_IsDeterministic() {
            Assert.AreEqual(UniqueId.Derive(Parent(), "drop", 3), UniqueId.Derive(Parent(), "drop", 3));
        }

        [Test]
        public void Derive_DiffersByParentKeyAndCounter() {
            UniqueId baseId = UniqueId.Derive(Parent(), "drop", 0);
            Assert.AreNotEqual(baseId, UniqueId.Derive(UniqueId.FromKey("base", "alucard"), "drop", 0));
            Assert.AreNotEqual(baseId, UniqueId.Derive(Parent(), "loot", 0));
            Assert.AreNotEqual(baseId, UniqueId.Derive(Parent(), "drop", 1));
        }

        [Test]
        public void Derive_IsIndependentOfTheOrderOfDifferentSpawnKeys() {
            // Each spawn key counts on its own, so spawning order across keys does not change any id.
            UniqueId parent = Parent();
            var first = new[] { UniqueId.Derive(parent, "drop", 0), UniqueId.Derive(parent, "loot", 0), UniqueId.Derive(parent, "drop", 1) };
            var second = new[] { UniqueId.Derive(parent, "loot", 0), UniqueId.Derive(parent, "drop", 0), UniqueId.Derive(parent, "drop", 1) };
            CollectionAssert.AreEquivalent(first, second);
        }

        [Test]
        public void Derive_WithATextKeyEqualsDerivingWithTheMatchingId() {
            Assert.AreEqual(
                UniqueId.Derive(Parent(), "drop", 2),
                UniqueId.Derive(Parent(), UniqueId.FromKey("drop"), 2));
        }

        [Test]
        public void Derive_CanChain() {
            UniqueId child = UniqueId.Derive(Parent(), "drop", 0);
            UniqueId grandchild = UniqueId.Derive(child, "coin", 0);
            Assert.AreEqual("base.dracula/drop#0/coin#0", grandchild.Text);
            Assert.AreNotEqual(child, grandchild);
        }

        [Test]
        public void Derive_RejectsARuntimeOnlyOrMissingParent() {
            Assert.Throws<ArgumentException>(() => UniqueId.Derive(UniqueId.RuntimeOnly(1), "drop", 0));
            Assert.Throws<ArgumentException>(() => UniqueId.Derive(default(UniqueId), "drop", 0));
        }

        [Test]
        public void Derive_RejectsABadKeyOrCounter() {
            Assert.Throws<ArgumentException>(() => UniqueId.Derive(Parent(), "", 0));
            Assert.Throws<ArgumentException>(() => UniqueId.Derive(Parent(), "a/b", 0));
            Assert.Throws<ArgumentException>(() => UniqueId.Derive(Parent(), UniqueId.RuntimeOnly(1), 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => UniqueId.Derive(Parent(), "drop", -1));
        }

        [Test]
        public void RuntimeOnlyCreationAndComparison_DoNotAllocate() {
            bool sink = false;
            AllocationAssert.AssertNoAllocations(() => {
                UniqueId a = UniqueId.RuntimeOnly(11);
                UniqueId b = UniqueId.RuntimeOnly(12);
                sink ^= a == b;
                sink ^= a.GetHashCode() == b.GetHashCode();
            });
            Assert.IsNotNull(sink.ToString());
        }

        // ----- Saving -----

        [Test]
        public void SaveString_RoundTripsASavedId() {
            UniqueId id = UniqueId.FromKey("base", "iron_sword");
            UniqueId back = UniqueId.Parse(id.ToSaveString());
            Assert.AreEqual(id, back);
            Assert.AreEqual(UniqueIdKind.Saved, back.Kind);
            Assert.AreEqual("base.iron_sword", back.Text);
        }

        [Test]
        public void SaveString_RoundTripsAGeneratedId() {
            UniqueId id = UniqueId.New();
            Assert.AreEqual(id, UniqueId.Parse(id.ToSaveString()));
        }

        [Test]
        public void SaveString_RoundTripsADerivedId() {
            UniqueId id = UniqueId.Derive(Parent(), "drop", 4);
            UniqueId back = UniqueId.Parse(id.ToSaveString());
            Assert.AreEqual(id, back);
            Assert.AreEqual("base.dracula/drop#4", back.Text);
        }

        [Test]
        public void SaveString_OfNoIdIsEmptyAndParsesBack() {
            Assert.AreEqual(string.Empty, default(UniqueId).ToSaveString());
            Assert.IsFalse(UniqueId.Parse("").IsValid);
        }

        [Test]
        public void SaveString_ThrowsForARuntimeOnlyId() {
            Assert.Throws<InvalidOperationException>(() => UniqueId.RuntimeOnly(5).ToSaveString());
        }

        [Test]
        public void UnitySerialization_RoundTripsEachSavableForm() {
            foreach (UniqueId id in new[] { UniqueId.FromKey("base", "iron_sword"), UniqueId.New(), UniqueId.Derive(Parent(), "drop", 2) }) {
                string json = JsonUtility.ToJson(new Holder { Id = id });
                UniqueId back = JsonUtility.FromJson<Holder>(json).Id;
                Assert.AreEqual(id, back, json);
                Assert.AreEqual(id.Kind, back.Kind, json);
            }
        }

        [Test]
        public void UnitySerialization_RoundTripsNoId() {
            UniqueId back = JsonUtility.FromJson<Holder>(JsonUtility.ToJson(new Holder())).Id;
            Assert.IsFalse(back.IsValid);
        }

        // ----- Pack rule -----

        [Test]
        public void PackPrefix_RoundTrips() {
            UniqueId id = UniqueId.FromKey("shadowcrypt", "iron_sword");
            Assert.AreEqual("shadowcrypt.iron_sword", id.Text);
            Assert.AreEqual("shadowcrypt", id.Pack);
            Assert.AreEqual("iron_sword", id.Key);

            UniqueId back = UniqueId.Parse(id.ToSaveString());
            Assert.AreEqual("shadowcrypt", back.Pack);
            Assert.AreEqual("iron_sword", back.Key);
        }

        [Test]
        public void PackPrefix_KeepsTwoPacksApart() {
            Assert.AreNotEqual(UniqueId.FromKey("base", "iron_sword"), UniqueId.FromKey("shadowcrypt", "iron_sword"));
        }

        [Test]
        public void PackPrefix_OfADerivedIdIsTheParents() {
            UniqueId id = UniqueId.Derive(Parent(), "items.drop", 0);
            Assert.AreEqual("base", id.Pack);
            Assert.IsTrue(id.HasPackPrefix("base"));
            Assert.IsNull(UniqueId.Derive(UniqueId.New(), "items.drop", 0).Pack);
        }

        [Test]
        public void PackPrefix_KeyMayContainDots() {
            UniqueId id = UniqueId.FromKey("base", "items.iron_sword");
            Assert.AreEqual("base", id.Pack);
            Assert.AreEqual("items.iron_sword", id.Key);
        }

        [Test]
        public void HasPackPrefix_MatchesWholePackIdsOnly() {
            UniqueId id = UniqueId.FromKey("base", "iron_sword");
            Assert.IsTrue(id.HasPackPrefix("base"));
            Assert.IsFalse(id.HasPackPrefix("bas"));
            Assert.IsFalse(id.HasPackPrefix("base.iron"));
            Assert.IsFalse(id.HasPackPrefix("shadowcrypt"));
            Assert.IsFalse(UniqueId.FromKey("base").HasPackPrefix("base"));
        }

        [Test]
        public void IsValidForPack_RequiresThePrefixOnReadableIdsOnly() {
            Assert.IsTrue(UniqueId.FromKey("base", "iron_sword").IsValidForPack("base"));
            Assert.IsFalse(UniqueId.FromKey("iron_sword").IsValidForPack("base"), "an unprefixed readable id is a validation error");
            Assert.IsFalse(UniqueId.FromKey("shadowcrypt", "iron_sword").IsValidForPack("base"));
            Assert.IsTrue(UniqueId.New().IsValidForPack("base"), "a generated id needs no prefix");
            Assert.IsTrue(UniqueId.Derive(Parent(), "drop", 0).IsValidForPack("base"), "derived from a prefixed parent");
            Assert.IsTrue(UniqueId.Derive(UniqueId.New(), "drop", 0).IsValidForPack("base"), "derived from a generated parent");
            Assert.IsFalse(UniqueId.Derive(UniqueId.FromKey("iron"), "drop", 0).IsValidForPack("base"), "derived from an unprefixed parent");
        }

        [Test]
        public void FromKey_RejectsAPackIdWithADotOrNoKey() {
            Assert.Throws<ArgumentException>(() => UniqueId.FromKey("a.b", "key"));
            Assert.Throws<ArgumentException>(() => UniqueId.FromKey("", "key"));
            Assert.Throws<ArgumentException>(() => UniqueId.FromKey("base", ""));
        }

        [Test]
        public void HasPackPrefix_DoesNotAllocate() {
            UniqueId id = UniqueId.FromKey("base", "iron_sword");
            bool sink = false;
            AllocationAssert.AssertNoAllocations(() => { sink ^= id.HasPackPrefix("base"); });
            Assert.IsNotNull(sink.ToString());
        }
    }
}
