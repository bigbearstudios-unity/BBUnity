using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Localization.Tests {
    public class LocalizedTextTests {

        [Test]
        public void Create_makes_a_valid_permanent_id() {
            var text = LocalizedText.Create("A goblin fang", "shown in the inventory", 20);
            Assert.That(text.HasId, Is.True);
            Assert.That(LocalizedText.IsValidId(text.TextId), Is.True);
            Assert.That(text.SourceText, Is.EqualTo("A goblin fang"));
            Assert.That(text.Note, Is.EqualTo("shown in the inventory"));
            Assert.That(text.MaxLength, Is.EqualTo(20));
        }

        [Test]
        public void Ids_are_different_for_each_text() {
            var ids = new HashSet<string>();
            for (var i = 0; i < 200; i++) ids.Add(LocalizedText.Create("x").TextId);
            Assert.That(ids.Count, Is.EqualTo(200));
        }

        [Test]
        public void A_default_text_has_no_id_and_empty_source() {
            var text = default(LocalizedText);
            Assert.That(text.HasId, Is.False);
            Assert.That(text.SourceText, Is.EqualTo(string.Empty));
            Assert.That(text.TextId, Is.EqualTo(string.Empty));
        }

        [TestCase("a1b2c3d4", true)]
        [TestCase("A1B2C3D4", false)]
        [TestCase("a1b2c3", false)]
        [TestCase("g1b2c3d4", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void Id_validity(string id, bool expected) {
            Assert.That(LocalizedText.IsValidId(id), Is.EqualTo(expected));
        }

        [Test]
        public void The_key_is_the_definition_id_then_the_text_id() {
            var text = LocalizedText.Create("x");
            Assert.That(text.GetKey("item.goblin_fang"), Is.EqualTo("item.goblin_fang." + text.TextId));
            Assert.Throws<ArgumentException>(() => text.GetKey(""));
        }

        [Test]
        public void Reordering_a_list_keeps_every_texts_key() {
            var list = new List<LocalizedText> { LocalizedText.Create("one"), LocalizedText.Create("two"), LocalizedText.Create("three") };
            var keys = new Dictionary<string, string>();
            foreach (var text in list) keys[text.SourceText] = text.GetKey("quest.find_fang");

            list.Reverse();
            list.Insert(1, LocalizedText.Create("inserted"));
            list.Sort((a, b) => string.CompareOrdinal(a.SourceText, b.SourceText));

            foreach (var text in list) {
                if (text.SourceText == "inserted") continue;
                Assert.That(text.GetKey("quest.find_fang"), Is.EqualTo(keys[text.SourceText]));
            }
        }

        [Test]
        public void Changing_the_source_text_keeps_the_id_and_a_new_id_changes_the_key() {
            var text = LocalizedText.Create("old");
            var edited = text.WithSource("new");
            Assert.That(edited.TextId, Is.EqualTo(text.TextId));
            Assert.That(edited.SourceText, Is.EqualTo("new"));
            Assert.That(text.WithNewId().TextId, Is.Not.EqualTo(text.TextId));
        }

        [Test]
        public void Resolve_uses_the_translation_and_falls_back_to_the_source() {
            var text = LocalizedText.Create("Goblin fang");
            var table = new DictionaryTextTable().Add(text.GetKey("item.fang"), "Dent de gobelin");
            Assert.That(text.Resolve("item.fang", table), Is.EqualTo("Dent de gobelin"));
            Assert.That(text.Resolve("item.other", table), Is.EqualTo("Goblin fang"));
            Assert.That(text.Resolve("item.fang", null), Is.EqualTo("Goblin fang"));
            table.Add(text.GetKey("item.empty"), "");
            Assert.That(text.Resolve("item.empty", table), Is.EqualTo("Goblin fang"));
        }

        [Test]
        public void Format_applies_the_message_syntax_to_the_resolved_text() {
            var text = LocalizedText.Create("{count, plural, one {# goblin fang} other {# goblin fangs}}");
            var formatter = new MessageFormatter();
            Assert.That(text.Format("item.fang", null, formatter, new TextArguments().With("count", 2)), Is.EqualTo("2 goblin fangs"));

            var table = new DictionaryTextTable().Add(text.GetKey("item.fang"), "{count, plural, one {# dent} other {# dents}}");
            Assert.That(text.Format("item.fang", table, formatter, new TextArguments().With("count", 1)), Is.EqualTo("1 dent"));
        }

        [Serializable]
        private class Holder {
            public List<LocalizedText> Texts = new List<LocalizedText>();
        }

        [Test]
        public void A_text_survives_serialization_with_its_id() {
            var holder = new Holder();
            holder.Texts.Add(LocalizedText.Create("first", "note", 5));
            var back = JsonUtility.FromJson<Holder>(JsonUtility.ToJson(holder));
            Assert.That(back.Texts[0].TextId, Is.EqualTo(holder.Texts[0].TextId));
            Assert.That(back.Texts[0].SourceText, Is.EqualTo("first"));
            Assert.That(back.Texts[0].Note, Is.EqualTo("note"));
            Assert.That(back.Texts[0].MaxLength, Is.EqualTo(5));
        }
    }
}
