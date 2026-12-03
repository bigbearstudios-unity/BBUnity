using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Identity.Tests {

    /// <summary>A definition with an id, for tests of the registries and the editor tools.</summary>
    public class TestDefinition : ScriptableObject, IIdentified {
        [SerializeField] private UniqueId _id;
        public UniqueId Id => _id;
        public static TestDefinition Create(UniqueId id, string name = "def") {
            var definition = CreateInstance<TestDefinition>();
            definition._id = id;
            definition.name = name;
            return definition;
        }
    }
}
