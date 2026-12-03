using System.Linq;
using System.Reflection;
using BBUnity.Core;
using BBUnity.Core.Tests;
using BBUnity.Editor.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Core.Tests {

    public class SettingsSectionStripperTests {

        private BBUnitySettings _settings;

        [SetUp]
        public void SetUp() {
            _settings = ScriptableObject.CreateInstance<BBUnitySettings>();
            // The editor-only values an author has set.
            var management = typeof(BBUnitySettings).GetField("_componentManagement", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_settings);
            typeof(BBUnitySettings.ComponentManagementSettings).GetField("_enabled", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(management, true);
            typeof(BBUnitySettings).GetField("_projectType", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_settings, BBUnitySettings.ProjectDimension.ThreeDimensional);
            _settings.AddSection(new TestRuntimeSection { Value = 7 });
            _settings.AddSection(new TestEditorSection { Note = "secret" });
        }

        [TearDown]
        public void TearDown() { Object.DestroyImmediate(_settings); }

        [Test]
        public void Stripping_clears_the_editor_only_sections_and_keeps_the_runtime_ones() {
            Assert.That(_settings.ComponentManagement.Enabled, Is.True);

            var cleared = SettingsSectionStripper.Strip(_settings);

            Assert.That(cleared, Is.EqualTo(3));   // Entities, ComponentManagement and the test editor section
            Assert.That(_settings.ComponentManagement.Enabled, Is.False);
            Assert.That(_settings.GetSection<TestEditorSection>(), Is.Null);
            Assert.That(_settings.GetSection<TestRuntimeSection>().Value, Is.EqualTo(7));
            Assert.That(_settings.ProjectType, Is.EqualTo(BBUnitySettings.ProjectDimension.ThreeDimensional));
        }

        [Test]
        public void The_editor_only_data_is_absent_from_the_stripped_serialized_form() {
            Assert.That(EditorJsonUtility.ToJson(_settings), Does.Contain("secret"));

            SettingsSectionStripper.Strip(_settings);

            var json = EditorJsonUtility.ToJson(_settings);
            Assert.That(json, Does.Not.Contain("secret"));
            Assert.That(json, Does.Not.Contain("TestEditorSection"));
            Assert.That(json, Does.Contain("TestRuntimeSection"));
        }

        [Test]
        public void Stripping_twice_changes_nothing_more() {
            SettingsSectionStripper.Strip(_settings);
            Assert.That(SettingsSectionStripper.Strip(_settings), Is.EqualTo(2));   // the two fixed sections are reset again; nothing is left in the list
            Assert.That(_settings.GetSection<TestRuntimeSection>().Value, Is.EqualTo(7));
        }

        [Test]
        public void A_backup_taken_before_stripping_restores_every_value() {
            var backup = EditorJsonUtility.ToJson(_settings);
            SettingsSectionStripper.Strip(_settings);

            EditorJsonUtility.FromJsonOverwrite(backup, _settings);

            Assert.That(_settings.ComponentManagement.Enabled, Is.True);
            Assert.That(_settings.GetSection<TestEditorSection>().Note, Is.EqualTo("secret"));
            Assert.That(_settings.GetSection<TestRuntimeSection>().Value, Is.EqualTo(7));
        }

        [Test]
        public void Stripping_a_copy_leaves_the_original_alone() {
            var copy = Object.Instantiate(_settings);
            try {
                SettingsSectionStripper.Strip(copy);
                Assert.That(copy.ComponentManagement.Enabled, Is.False);
                Assert.That(_settings.ComponentManagement.Enabled, Is.True);
                Assert.That(_settings.GetSection<TestEditorSection>(), Is.Not.Null);
            } finally {
                Object.DestroyImmediate(copy);
            }
        }

        [Test]
        public void Every_section_type_declares_a_scope() {
            var missing = SettingsSectionStripper.SectionsWithoutScope();
            Assert.That(missing, Is.Empty, string.Join(", ", missing.Select(t => t.Name)));
        }

        [Test]
        public void The_type_index_lists_the_section_types_the_package_defines() {
            var types = TypeIndex.Get<BBUnitySettingsSection>();
            Assert.That(types, Does.Contain(typeof(BBUnitySettings.EntitySettings)));
            Assert.That(types, Does.Contain(typeof(BBUnitySettings.ComponentManagementSettings)));
        }
    }
}
