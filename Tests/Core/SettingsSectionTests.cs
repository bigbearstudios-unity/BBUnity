using System;
using BBUnity.Core;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Core.Tests {

    public class SettingsSectionTests {

        private BBUnitySettings _settings;

        [SetUp]
        public void SetUp() { _settings = ScriptableObject.CreateInstance<BBUnitySettings>(); }

        [TearDown]
        public void TearDown() { UnityEngine.Object.DestroyImmediate(_settings); }

        [Test]
        public void A_runtime_section_is_added_and_read_back() {
            _settings.AddSection(new TestRuntimeSection { Value = 9 });
            Assert.That(_settings.GetSection<TestRuntimeSection>().Value, Is.EqualTo(9));
            Assert.That(_settings.GetSection<TestEditorSection>(), Is.Null);
        }

        [Test]
        public void There_is_one_section_per_type() {
            _settings.AddSection(new TestRuntimeSection());
            Assert.Throws<InvalidOperationException>(() => _settings.AddSection(new TestRuntimeSection()));
            Assert.Throws<ArgumentNullException>(() => _settings.AddSection(null));
        }

        [Test]
        public void A_section_type_reports_its_declared_scope() {
            Assert.That(BBUnitySettingsSection.ScopeOf(typeof(TestRuntimeSection)), Is.EqualTo(SettingsSectionScope.Runtime));
            Assert.That(BBUnitySettingsSection.ScopeOf(typeof(TestEditorSection)), Is.EqualTo(SettingsSectionScope.EditorOnly));
            Assert.That(BBUnitySettingsSection.ScopeOf(typeof(string)), Is.Null);
        }

        [Test]
        public void The_existing_sections_are_editor_only() {
            Assert.That(BBUnitySettingsSection.ScopeOf(typeof(BBUnitySettings.EntitySettings)), Is.EqualTo(SettingsSectionScope.EditorOnly));
            Assert.That(BBUnitySettingsSection.ScopeOf(typeof(BBUnitySettings.ComponentManagementSettings)), Is.EqualTo(SettingsSectionScope.EditorOnly));
        }

        [Test]
        public void Sections_survive_serialization_with_their_values() {
            _settings.AddSection(new TestRuntimeSection { Value = 11 });
            var json = JsonUtility.ToJson(_settings);
            var copy = ScriptableObject.CreateInstance<BBUnitySettings>();
            try {
                JsonUtility.FromJsonOverwrite(json, copy);
                Assert.That(copy.GetSection<TestRuntimeSection>().Value, Is.EqualTo(11));
            } finally {
                UnityEngine.Object.DestroyImmediate(copy);
            }
        }

        [Test]
        public void Section_is_an_extension_point_so_the_type_index_can_list_the_section_types() {
            Assert.That(Attribute.IsDefined(typeof(BBUnitySettingsSection), typeof(ExtensionPointAttribute)), Is.True);
            using (TypeIndex.Isolate()) {
                TypeIndex.Register(typeof(BBUnitySettingsSection), typeof(TestRuntimeSection), typeof(TestEditorSection));
                Assert.That(TypeIndex.Get<BBUnitySettingsSection>(), Is.EquivalentTo(new[] { typeof(TestRuntimeSection), typeof(TestEditorSection) }));
            }
        }
    }
}
