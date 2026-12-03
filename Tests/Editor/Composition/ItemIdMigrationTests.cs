using System.Collections.Generic;
using BBUnity.Composition.Tests;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Editor.Composition.Tests {

    public class ItemIdMigrationTests {

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown() {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private TestItemDefinition Item() {
            var item = ScriptableObject.CreateInstance<TestItemDefinition>();
            _made.Add(item);
            return item;
        }

        [Test]
        public void It_gives_a_trait_saved_without_an_id_one_and_a_dry_run_does_not() {
            var item = Item();
            var trait = new StackTrait();
            item.AddTrait(trait);
            // A trait saved before ids existed: it has none.
            trait.UseId(default(BBUnity.Composition.ItemId));
            var migration = new ItemIdMigration(() => new[] { (BBUnity.Composition.TraitedDefinition)item });

            var dry = migration.Run(true);
            Assert.That(dry.Changes.Count, Is.EqualTo(1));
            Assert.That(trait.Id.IsValid, Is.False);

            var applied = migration.Run(false);
            Assert.That(applied.Errors, Is.Empty);
            Assert.That(trait.Id.IsValid, Is.True);
        }

        [Test]
        public void It_repairs_a_duplicated_id_and_running_twice_changes_nothing_the_second_time() {
            var item = Item();
            var a = new StackTrait();
            var b = new WeightedTrait();
            item.AddTrait(a);
            item.AddTrait(b);
            b.UseId(a.Id);
            var migration = new ItemIdMigration(() => new[] { (BBUnity.Composition.TraitedDefinition)item });

            Assert.That(migration.Run(false).Changes.Count, Is.EqualTo(1));
            Assert.That(b.Id, Is.Not.EqualTo(a.Id));
            Assert.That(migration.Run(false).Changes, Is.Empty);
        }
    }
}
