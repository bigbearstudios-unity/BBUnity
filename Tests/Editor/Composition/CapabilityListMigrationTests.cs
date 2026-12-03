using System.Collections.Generic;
using System.Linq;
using BBUnity.Composition;
using BBUnity.Editor.Composition;
using BBUnity.Editor.Migrations;
using BBUnity.Entities.Building;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Composition.Tests {

    public class CapabilityListMigrationTests {

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown() {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private EntityCapabilityDefinition Capability(string name) {
            var c = ScriptableObject.CreateInstance<EntityCapabilityDefinition>();
            c.name = name;
            _made.Add(c);
            return c;
        }

        private EntityDefinition DefinitionWith(params EntityCapabilityDefinition[] capabilities) {
            var d = ScriptableObject.CreateInstance<EntityDefinition>();
            d.name = "Enemy";
            _made.Add(d);
            var so = new SerializedObject(d);
            var list = so.FindProperty("_capabilities");
            list.arraySize = capabilities.Length;
            for (var i = 0; i < capabilities.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = capabilities[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return d;
        }

        private static CapabilityListMigration For(params EntityDefinition[] definitions) {
            return new CapabilityListMigration(() => definitions);
        }

        [Test]
        public void A_dry_run_reports_the_definition_and_changes_nothing() {
            var d = DefinitionWith(Capability("Damageable"), Capability("Visual"));
            var report = For(d).Run(true);
            Assert.That(report.Changes.Count, Is.EqualTo(1));
            Assert.That(report.Changes[0], Does.Contain("Enemy").And.Contain("2"));
            Assert.That(d.LegacyCapabilityCount, Is.EqualTo(2));
            Assert.That(d.OwnTraits, Is.Empty);
        }

        [Test]
        public void Applying_moves_the_capabilities_into_traits_in_order_and_building_sees_the_same_list() {
            var a = Capability("Damageable");
            var b = Capability("Visual");
            var d = DefinitionWith(a, b);
            var before = d.Capabilities.ToList();

            For(d).Run(false);

            Assert.That(d.LegacyCapabilityCount, Is.EqualTo(0));
            Assert.That(d.OwnTraits.Count, Is.EqualTo(2));
            Assert.That(d.GetAll<CapabilityTrait>().Select(t => t.Capability), Is.EqualTo(new[] { a, b }));
            Assert.That(d.Capabilities, Is.EqualTo(before));
        }

        [Test]
        public void Running_again_changes_nothing() {
            var d = DefinitionWith(Capability("Damageable"));
            var migration = For(d);
            migration.Run(false);
            var second = migration.Run(false);
            Assert.That(second.Changes, Is.Empty);
            Assert.That(d.OwnTraits.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_definition_with_no_capabilities_is_left_alone_and_empty_slots_are_skipped() {
            var empty = DefinitionWith();
            var report = For(empty).Run(false);
            Assert.That(report.Changes, Is.Empty);

            var withHole = DefinitionWith(Capability("Visual"), null);
            For(withHole).Run(false);
            Assert.That(withHole.OwnTraits.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_migrated_definition_validates_cleanly() {
            var d = DefinitionWith(Capability("Damageable"));
            For(d).Run(false);
            Assert.That(BBUnity.Support.Validation.ValidatableExtensions.Validate(d), Is.Empty);
        }

        [Test]
        public void The_service_applies_it_once_and_records_it() {
            var record = ScriptableObject.CreateInstance<MigrationRecordAsset>();
            _made.Add(record);
            var service = new MigrationService(record, false);
            var d = DefinitionWith(Capability("Damageable"));
            var migration = For(d);

            Assert.That(service.Apply(migration).Changes.Count, Is.EqualTo(1));
            Assert.That(service.Apply(migration).SkippedAlreadyApplied, Is.True);
        }
    }
}
