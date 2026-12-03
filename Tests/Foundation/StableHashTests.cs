using NUnit.Framework;

using BBUnity.TestSupport;

namespace BBUnity.Tests {
    public class StableHashTests {

        // These are the saved-data contract. Never edit them to make a change pass.
        [TestCase("", 0xcbf29ce484222325UL)]
        [TestCase("a", 0xaf63dc4c8601ec8cUL)]
        [TestCase("foobar", 0x85944171f73967e8UL)]
        [TestCase("base.iron_sword", 0xfd5eca812f5604e2UL)]
        [TestCase("Boss_Dracula", 0x051df3abd8476bc9UL)]
        public void Hash_String_MatchesGoldenValues(string input, ulong expected) {
            Assert.AreEqual(expected, StableHash.Hash(input));
        }

        [Test]
        public void Hash_String_UsesUtf8ForNonAscii() {
            Assert.AreEqual(0x0ac21707b7181e01UL, StableHash.Hash("é"), "two-byte character");
            Assert.AreEqual(0xfeff073875020288UL, StableHash.Hash("\U0001F600"), "surrogate pair, four bytes");
        }

        [Test]
        public void Hash_String_HashesALoneSurrogateAsReplacementCharacter() {
            Assert.AreEqual(0x6f6d661b9658624aUL, StableHash.Hash("\ud800"));
            Assert.AreEqual(StableHash.Hash("\ud800"), StableHash.Hash("�"));
        }

        [Test]
        public void Hash_NullString_IsTheEmptyHash() {
            Assert.AreEqual(StableHash.Empty, StableHash.Hash((string)null));
            Assert.AreEqual(StableHash.Empty, StableHash.Hash(""));
        }

        [TestCase(0UL, 0xa8c7f832281a39c5UL)]
        [TestCase(1UL, 0x89cd31291d2aefa4UL)]
        [TestCase(ulong.MaxValue, 0x8cf51a8bfca3883dUL)]
        public void Hash_Value_MatchesGoldenValues(ulong input, ulong expected) {
            Assert.AreEqual(expected, StableHash.Hash(input));
        }

        [Test]
        public void Combine_MatchesGoldenValues() {
            Assert.AreEqual(0xdedffd6db13823f9UL, StableHash.Combine(StableHash.Hash("room"), 3));
            Assert.AreEqual(0x3c387752f6ac379eUL,
                StableHash.Combine(StableHash.Combine(StableHash.Hash("seed"), StableHash.Hash("kind")), 7));
        }

        [Test]
        public void Combine_DependsOnOrder() {
            ulong h = StableHash.Hash("x");
            Assert.AreNotEqual(StableHash.Combine(StableHash.Combine(h, 1), 2), StableHash.Combine(StableHash.Combine(h, 2), 1));
        }

        [Test]
        public void Combine_KeepsStringBoundaries() {
            ulong ab_c = StableHash.Combine(StableHash.Hash("ab"), StableHash.Hash("c"));
            ulong a_bc = StableHash.Combine(StableHash.Hash("a"), StableHash.Hash("bc"));
            Assert.AreNotEqual(ab_c, a_bc);
        }

        [Test]
        public void Hash_IsTheSameOnEveryCall() {
            Assert.AreEqual(StableHash.Hash("same"), StableHash.Hash(new string(new[] { 's', 'a', 'm', 'e' })));
        }

        [Test]
        public void Hash_DoesNotAllocate() {
            string text = "base.iron_sword";
            ulong sink = 0;
            AllocationAssert.AssertNoAllocations(() => {
                sink ^= StableHash.Hash(text);
                sink ^= StableHash.Hash(sink);
                sink ^= StableHash.Combine(sink, 42);
            });
            Assert.AreNotEqual(0UL, sink | 1UL);
        }
    }
}
