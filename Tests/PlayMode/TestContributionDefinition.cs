using System;
using BBUnity.Composition;

namespace BBUnity.Composition.Tests {

    [Serializable] public struct TestLootEntry { public string Item; public int Weight; }

    /// <summary>A contribution asset for a loot table, for tests. In its own file because Unity ties an asset class to the file named after it.</summary>
    public class TestContributionDefinition : ContributionDefinition<TestLootEntry> { }
}
