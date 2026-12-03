using System;
using System.Collections.Generic;
using UnityEngine;
using BBUnity.Entities.Building;


namespace BBUnity.Core {

    /// <summary>Whether a settings section is read by the running game or only by the editor.</summary>
    public enum SettingsSectionScope {

        /// <summary>Ships in the build: loaded at boot from the always-direct settings asset and read by the game.</summary>
        Runtime,

        /// <summary>Authoring configuration only. The build step clears it from the built data.</summary>
        EditorOnly,
    }

    /// <summary>Declares the scope of a settings section. A section without it is reported as a mistake by the tests and the build step.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class SettingsSectionAttribute : Attribute {

        public SettingsSectionAttribute(SettingsSectionScope scope) {
            Scope = scope;
        }

        public SettingsSectionScope Scope { get; }
    }

    /// <summary>
    /// The base of a section of <see cref="BBUnitySettings"/> (the entity-building options, the localization settings, the
    /// diagnostics settings). Each section class declares its scope with <see cref="SettingsSectionAttribute"/>; the type index
    /// lists them. A system adds a runtime section with <see cref="BBUnitySettings.AddSection"/> and reads it with
    /// <see cref="BBUnitySettings.GetSection{T}"/>.
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class BBUnitySettingsSection {

        /// <summary>The declared scope of a section type, or null if it declares none.</summary>
        public static SettingsSectionScope? ScopeOf(Type sectionType) {
            var attribute = (SettingsSectionAttribute)Attribute.GetCustomAttribute(sectionType, typeof(SettingsSectionAttribute), false);
            return attribute == null ? (SettingsSectionScope?)null : attribute.Scope;
        }
    }

    /// <summary>The sections that are held in a list, one per type. A wrapper so one drawer can offer the types.</summary>
    [Serializable]
    public sealed class SettingsSectionList {

        [SerializeReference] private List<BBUnitySettingsSection> _sections = new List<BBUnitySettingsSection>();

        public IReadOnlyList<BBUnitySettingsSection> Items => _sections;

        public T Get<T>() where T : BBUnitySettingsSection {
            foreach (var section in _sections) {
                if (section is T typed) return typed;
            }
            return null;
        }

        public void Add(BBUnitySettingsSection section) {
            if (section == null) throw new ArgumentNullException(nameof(section));
            foreach (var existing in _sections) {
                if (existing != null && existing.GetType() == section.GetType()) {
                    throw new InvalidOperationException("The settings already have a " + section.GetType().Name + " section.");
                }
            }
            _sections.Add(section);
        }

        /// <summary>Removes the sections the predicate selects. Returns how many went.</summary>
        public int RemoveWhere(Predicate<BBUnitySettingsSection> match) {
            return _sections.RemoveAll(match);
        }
    }

    /// <summary>
    /// Project-wide BBUnity configuration. Must live at Assets/Resources/BBUnitySettings.asset —
    /// same reasoning as BootSettings, loaded via Resources so it's reachable with nothing else
    /// set up yet. Currently holds:
    ///
    /// - ProjectType: whether this project is 2D or 3D. Nothing reads this yet, but it's the
    ///   natural place to eventually gate which of Entity2D/Entity3D's building tools even apply.
    /// - Entities: everything to do with the entity-building system, grouped in one section
    ///   (EntitySettings). Currently AdditionalComponentTypes: Unity's own built-in components (Rigidbody2D, BoxCollider2D,
    ///   ...) that should appear in the entity-building system's Component Type dropdown. BBUnity
    ///   never appears in this specific list — it's exclusively for the Unity components a
    ///   project opts into, since BBUnity's own types are already covered automatically (see
    ///   ComponentTypeReferenceDrawer, Editor: every EntityController subclass and everything
    ///   explicitly marked [CapabilityComponent]).
    ///
    /// Every section declares whether it is Runtime (shipped, read by the game) or EditorOnly
    /// (SettingsSectionAttribute); a build clears the EditorOnly sections from the built data.
    ///
    /// - ComponentManagement: the on/off switch (and later, options) for the Inspector's
    ///   component sub categories / hidden components tooling.
    /// </summary>
    [CreateAssetMenu(fileName = "BBUnitySettings", menuName = "BBUnity/Core/BBUnity Settings")]
    public class BBUnitySettings : ScriptableObject {

        public enum ProjectDimension {
            [InspectorName("2D")]
            TwoDimensional,

            [InspectorName("3D")]
            ThreeDimensional
        }

        /// <summary>
        /// The Entities section of the settings — everything that configures the entity-building
        /// system lives here so it shows as one foldout in the Inspector and new entity options
        /// have an obvious home.
        /// </summary>
        [Serializable, SettingsSection(SettingsSectionScope.EditorOnly)]
        public class EntitySettings : BBUnitySettingsSection {

            [SerializeField, Tooltip("Unity's own built-in component types to offer in the entity-building system's Component Type dropdown.")]
            private List<UnityComponentTypeReference> _additionalComponentTypes = new List<UnityComponentTypeReference>();

            public IReadOnlyList<UnityComponentTypeReference> AdditionalComponentTypes {
                get { return _additionalComponentTypes; }
            }
        }

        /// <summary>
        /// Inspector tooling that groups a GameObject's components into sub categories by rules
        /// (a preset of component type -> category rules, edited in Window > BBUnity > Component
        /// Presets). More options for it will be added here as the tooling grows.
        /// </summary>
        [Serializable, SettingsSection(SettingsSectionScope.EditorOnly)]
        public class ComponentManagementSettings : BBUnitySettingsSection {

            [SerializeField, Tooltip("Turns the component management tools in the Inspector on or off. When off, the Inspector looks exactly as Unity draws it.")]
            private bool _enabled = false;

            [SerializeField, Tooltip("Which preset of category rules to use. Empty is the built-in BBUnity preset; otherwise the GUID of a preset asset. Chosen from the dropdown, not typed.")]
            private string _preset = string.Empty;

            public bool Enabled {
                get { return _enabled; }
            }

            public string Preset {
                get { return _preset; }
            }
        }

        private const string ResourcePath = "BBUnitySettings";

        [SerializeField]
        private ProjectDimension _projectType = ProjectDimension.TwoDimensional;

        [SerializeField]
        private EntitySettings _entities = new EntitySettings();

        [SerializeField]
        private ComponentManagementSettings _componentManagement = new ComponentManagementSettings();

        [SerializeField]
        private SettingsSectionList _sections = new SettingsSectionList();

        /// <summary>The sections systems have added (one per type). The Entities and ComponentManagement sections above are fixed fields.</summary>
        public SettingsSectionList Sections {
            get { return _sections; }
        }

        /// <summary>A section a system added, or null if the settings have none of that type.</summary>
        public T GetSection<T>() where T : BBUnitySettingsSection {
            return _sections.Get<T>();
        }

        /// <summary>Adds a section. One per type: a second of the same type throws.</summary>
        public void AddSection(BBUnitySettingsSection section) {
            _sections.Add(section);
        }

        public ProjectDimension ProjectType {
            get { return _projectType; }
        }

        public EntitySettings Entities {
            get { return _entities; }
        }

        public ComponentManagementSettings ComponentManagement {
            get { return _componentManagement; }
        }

        public static BBUnitySettings Load() {
            return Resources.Load<BBUnitySettings>(ResourcePath);
        }
    }
}
