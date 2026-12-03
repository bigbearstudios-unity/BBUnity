using System;
using BBUnity.Identity;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace BBUnity.Editor.Toolkit {

    /// <summary>
    /// What the definition editor windows do to an asset: make one where the developer chooses (the save dialog picks the folder and
    /// the file name), and the header above the selected one with its asset name, Ping, Duplicate and Delete.
    /// </summary>
    internal static class DefinitionActions {

        /// <summary>
        /// Asks where to save, then creates the asset with the file name as its name. Returns null if the dialog was cancelled.
        /// </summary>
        public static T Create<T>(Type type, string title, string defaultFolder) where T : NamedDefinition {
            var defaultName = ObjectNames.NicifyVariableName(type.Name.Replace("Definition", string.Empty));
            var path = EditorUtility.SaveFilePanelInProject(title, defaultName, "asset", "Choose a folder and a name.", defaultFolder);
            if (string.IsNullOrEmpty(path)) return null;

            var asset = (T)ScriptableObject.CreateInstance(type);
            AssetDatabase.CreateAsset(asset, path);

            // The name the developer typed is the asset's name too. Applying it also gives the new definition its id.
            var serialized = new SerializedObject(asset);
            var nameProperty = serialized.FindProperty("_name");
            if (nameProperty != null) nameProperty.stringValue = System.IO.Path.GetFileNameWithoutExtension(path);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        /// <summary>The header of a selected asset. <paramref name="changed"/> is told the asset to select afterwards (null after a delete).</summary>
        public static VisualElement CreateHeader(UnityEngine.Object asset, string typeLabel, Action<UnityEngine.Object> changed) {
            var header = new VisualElement();
            header.style.marginBottom = 6;

            var name = new TextField("Asset Name") { value = asset.name, isDelayed = true };
            name.RegisterValueChangedCallback(change => {
                if (string.IsNullOrWhiteSpace(change.newValue)) { name.SetValueWithoutNotify(asset.name); return; }
                var error = AssetDatabase.RenameAsset(AssetDatabase.GetAssetPath(asset), change.newValue.Trim());
                if (!string.IsNullOrEmpty(error)) Debug.LogWarning("BBUnity: " + error);
                changed(asset);
            });
            header.Add(name);

            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.Add(new Button(() => EditorGUIUtility.PingObject(asset)) { text = "Ping" });
            buttons.Add(new Button(() => Duplicate(asset, changed)) { text = "Duplicate" });
            buttons.Add(new Button(() => Delete(asset, typeLabel, changed)) { text = "Delete" });
            header.Add(buttons);
            return header;
        }

        private static void Duplicate(UnityEngine.Object asset, Action<UnityEngine.Object> changed) {
            var source = AssetDatabase.GetAssetPath(asset);
            var target = AssetDatabase.GenerateUniqueAssetPath(System.IO.Path.ChangeExtension(source, null) + " Copy.asset");
            if (!AssetDatabase.CopyAsset(source, target)) return;

            // A copy must not share the original's id.
            var copy = AssetDatabase.LoadAssetAtPath<NamedDefinition>(target);
            if (copy != null) {
                var serialized = new SerializedObject(copy);
                var text = serialized.FindProperty("_uniqueId._text");
                if (text != null) {
                    text.stringValue = UniqueId.New().Text;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.SaveAssets();
                }
            }
            changed(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(target));
        }

        private static void Delete(UnityEngine.Object asset, string typeLabel, Action<UnityEngine.Object> changed) {
            if (!EditorUtility.DisplayDialog("Delete " + typeLabel, "Delete '" + asset.name + "'? Anything that uses it will lose the reference.", "Delete", "Cancel")) return;
            AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(asset));
            changed(null);
        }
    }
}
