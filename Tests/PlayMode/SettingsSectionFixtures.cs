using System;
using BBUnity.Core;

namespace BBUnity.Core.Tests {

    [Serializable, SettingsSection(SettingsSectionScope.Runtime)]
    public class TestRuntimeSection : BBUnitySettingsSection {
        public int Value = 3;
    }

    [Serializable, SettingsSection(SettingsSectionScope.EditorOnly)]
    public class TestEditorSection : BBUnitySettingsSection {
        public string Note = "authoring";
    }
}
