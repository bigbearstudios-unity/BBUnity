using BBUnity.Localization;
using UnityEngine;

namespace BBUnity.Identity {

    /// <summary>
    /// The base of a definition asset that has a permanent id and a name: the id, the name the developer typed (which is also the
    /// text shown when there is no translation) and the permanent text id its translations key on. Traited definitions (items,
    /// entities, statistics), tags, factions and statistic sets derive from it, so they all name things the same way.
    /// </summary>
    public abstract class NamedDefinition : ScriptableObject, IIdentified {

        [SerializeField] private UniqueId _uniqueId;
        [SerializeField, Tooltip("The name shown in the game. It is also the text used when there is no translation. Empty uses the asset's file name.")]
        private string _name;
        [SerializeField, HideInInspector] private LocalizedText _nameText;

        public UniqueId Id => _uniqueId;

        /// <summary>
        /// The name the developer typed, which is also the fallback when there is no translation; the asset's file name when none
        /// was typed. (<c>name</c>, in lower case, is always the asset's file name.)
        /// </summary>
        public string Name => string.IsNullOrEmpty(_name) ? name : _name;

        /// <summary>The name as translatable text: <see cref="Name"/> as the source text, under the permanent text id the translations key on.</summary>
        public LocalizedText NameText => _nameText.WithSource(Name);

        /// <summary>The name to show: the table's translation of the name, or <see cref="Name"/> when there is none.</summary>
        public string DisplayName(ITextTable table) {
            var definitionId = _uniqueId.Text;
            if (table == null || string.IsNullOrEmpty(definitionId) || !_nameText.HasId) return Name;
            return NameText.Resolve(definitionId, table);
        }

#if UNITY_EDITOR
        // A definition's id is generated when the asset is created and never derived from its name or path.
        protected virtual void Reset() {
            EnsureId();
        }

        protected virtual void OnValidate() {
            EnsureId();
        }

        private void EnsureId() {
            var changed = false;
            if (!_uniqueId.IsValid) {
                _uniqueId = UniqueId.New();
                changed = true;
            }
            // The name's text id is permanent, so its translations keep their keys however the name is edited.
            if (!_nameText.HasId) {
                _nameText = LocalizedText.Create(string.Empty);
                changed = true;
            }
            if (changed) UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
