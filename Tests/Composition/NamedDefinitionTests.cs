using System.Collections.Generic;
using System.Reflection;
using BBUnity.Identity;
using BBUnity.Social;
using BBUnity.Statistics;
using BBUnity.Tags;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Composition.Tests {

    /// <summary>Every definition with an id and a name (traited definitions, tags, factions, statistic sets) names things the same way.</summary>
    public class NamedDefinitionTests {

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown() {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private T Make<T>(string fileName) where T : NamedDefinition {
            var instance = ScriptableObject.CreateInstance<T>();
            instance.name = fileName;
            _made.Add(instance);
            return instance;
        }

        private static void TypeName(NamedDefinition definition, string typed) {
            typeof(NamedDefinition).GetField("_name", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(definition, typed);
        }

        [Test]
        public void A_tag_a_faction_and_a_statistic_set_use_the_file_name_until_a_name_is_typed() {
            var tag = Make<TagDefinition>("Tag_Fire");
            var faction = Make<FactionDefinition>("Faction_Undead");
            var set = Make<StatisticSetDefinition>("StatisticSet_Skeleton");

            Assert.That(tag.Name, Is.EqualTo("Tag_Fire"));
            Assert.That(faction.Name, Is.EqualTo("Faction_Undead"));
            Assert.That(set.Name, Is.EqualTo("StatisticSet_Skeleton"));

            TypeName(tag, "Fire");
            TypeName(faction, "Undead");
            TypeName(set, "Skeleton");

            Assert.That(tag.Name, Is.EqualTo("Fire"));
            Assert.That(faction.Name, Is.EqualTo("Undead"));
            Assert.That(set.Name, Is.EqualTo("Skeleton"));
            Assert.That(tag.name, Is.EqualTo("Tag_Fire"), "the lower-case name is always the file name");
        }

        [Test]
        public void With_no_translation_table_the_display_name_is_the_name() {
            var tag = Make<TagDefinition>("Tag_Fire");
            TypeName(tag, "Fire");

            Assert.That(tag.DisplayName(null), Is.EqualTo("Fire"));
        }

        [Test]
        public void An_entity_definition_has_one_name_and_it_falls_back_to_the_file_name() {
            var entity = Make<BBUnity.Entities.Building.EntityDefinition>("Enemy");

            Assert.That(entity.Name, Is.EqualTo("Enemy"));
        }
    }
}
