using System;
using BBUnity.Composition;

namespace BBUnity.Composition.Tests {

    /// <summary>A definition kind that accepts item traits, for tests. In its own file because Unity ties an asset class to the file named after it.</summary>
    public class TestItemDefinition : TraitedDefinition {
        public override Type TraitFamily => typeof(ItemTrait);
    }
}
