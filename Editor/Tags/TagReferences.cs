using System.Collections.Generic;
using BBUnity.Entities.Building;
using BBUnity.Statistics;
using BBUnity.StatusEffects;
using BBUnity.Tags;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Tags {

    /// <summary>One place a tag is used: the asset holding it, what kind of owner that is, and where in the asset.</summary>
    public sealed class TagReference {

        public UnityEngine.Object Owner;
        /// <summary>The kind of owner the Tag Editor filters by ("Statistic", "Entity", "Status Effect", "Tag"...).</summary>
        public string OwnerType;
        /// <summary>The property in the owner that holds the tag ("_tags._tags.Array.data[0]").</summary>
        public string Property;
    }

    /// <summary>
    /// Finds where a tag is used, for the Tag Editor's References table. It looks at every serialized reference inside the assets it is
    /// given (nested items and conditions included), so a tag used in a statistic's behavior, an entity's permanent tags or another tag's
    /// parent is found without each system registering itself. Plain logic over the list it is given, so it can be tested.
    /// </summary>
    public static class TagReferences {

        /// <summary>Every reference to the tag in the assets, other than the tag's own asset.</summary>
        public static List<TagReference> Find(TagDefinition tag, IEnumerable<UnityEngine.Object> assets) {
            var found = new List<TagReference>();
            if (tag == null) return found;

            foreach (var asset in assets) {
                if (asset == null || asset == tag) continue;
                var serialized = new SerializedObject(asset);
                var property = serialized.GetIterator();
                var enterChildren = true;
                while (property.Next(enterChildren)) {
                    enterChildren = true;
                    if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                    if (property.objectReferenceValue != tag) continue;
                    found.Add(new TagReference { Owner = asset, OwnerType = OwnerTypeOf(asset), Property = property.propertyPath });
                }
            }
            return found;
        }

        /// <summary>The kinds of owner among the references, sorted, for the filter's choices.</summary>
        public static List<string> OwnerTypes(IEnumerable<TagReference> references) {
            var types = new SortedSet<string>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var reference in references) types.Add(reference.OwnerType);
            return new List<string>(types);
        }

        /// <summary>The references of one owner type; null or empty means all of them.</summary>
        public static List<TagReference> Filter(IEnumerable<TagReference> references, string ownerType) {
            var shown = new List<TagReference>();
            foreach (var reference in references) {
                if (string.IsNullOrEmpty(ownerType) || reference.OwnerType == ownerType) shown.Add(reference);
            }
            return shown;
        }

        /// <summary>
        /// The owner type of an asset. The families a developer thinks in (Statistic, Entity) collapse their subclasses; anything else
        /// is its class name without "Definition", so a Weapon definition shows as "Weapon" with no code here for it.
        /// </summary>
        public static string OwnerTypeOf(UnityEngine.Object owner) {
            if (owner is StatisticDefinition) return "Statistic";
            if (owner is StatisticSetDefinition) return "Statistic Set";
            if (owner is EntityDefinition) return "Entity";
            if (owner is StatusEffectDefinition) return "Status Effect";
            if (owner is TagDefinition) return "Tag";
            var name = owner.GetType().Name;
            if (name.EndsWith("Definition")) name = name.Substring(0, name.Length - "Definition".Length);
            return ObjectNames.NicifyVariableName(name);
        }
    }
}
