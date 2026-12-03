using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using BBUnity.Composition;
using BBUnity.Statistics;
using BBUnity.Support.Validation;
using BBUnity.Tags;

namespace BBUnity.Entities.Building {

    /// <summary>
    /// A named, project-specific composition of EntityCapabilityDefinitions — "Enemy", "Projectile",
    /// "Shopkeeper NPC", whatever a given game needs. This is the thing the "Entity Type"
    /// dropdown lists (every EntityDefinition asset found in the project, via AssetDatabase — never
    /// a hardcoded enum), and the thing new archetypes are added as: an asset, not a code change.
    /// Components/ChildObjects exist for the odd one-off that doesn't earn its own reusable
    /// EntityCapabilityDefinition — e.g. a Rigidbody2D specific to this one definition's physics needs.
    /// </summary>
    [CreateAssetMenu(fileName = "New Entity Definition", menuName = "BBUnity/Entities/Building/Entity Definition")]
    public class EntityDefinition : TraitedDefinition {

        [SerializeField]
        [FormerlySerializedAs("_blocks")]
        private List<EntityCapabilityDefinition> _capabilities = new List<EntityCapabilityDefinition>();

        [SerializeField, Tooltip("Root components specific to this definition alone, not worth their own EntityCapabilityDefinition.")]
        private List<ComponentSpec> _components = new List<ComponentSpec>();

        [SerializeField, Tooltip("Child objects specific to this definition alone, not worth their own EntityCapabilityDefinition.")]
        private List<ChildObjectSpec> _childObjects = new List<ChildObjectSpec>();

        [SerializeField, Tooltip("Tags every entity built from this definition carries for its whole life (Player, Undead). The entity itself is their source, so nothing removes them.")]
        private TagSet _permanentTags;

        /// <summary>The tags every entity of this kind has from the start.</summary>
        public TagSet PermanentTags => _permanentTags;

        [SerializeField, Tooltip("The statistics every entity built from this definition has: a Statistic Set, which can inherit from another (Skeleton, then Skeleton Brute) and replace parts of a statistic's behaviors per entry.")]
        private StatisticSetDefinition _statisticSet;

        /// <summary>The set that lists this entity's statistics, or null for none.</summary>
        public StatisticSetDefinition StatisticSet => _statisticSet;

        public void SetStatisticSet(StatisticSetDefinition set) {
            _statisticSet = set;
        }

        private static readonly IReadOnlyList<StatisticEntry> NoEntries = new StatisticEntry[0];

        /// <summary>
        /// The statistics an entity built from this definition gets, one entry per statistic: the set's resolved entries (its
        /// parents' with its own applied on top). Empty with no set.
        /// </summary>
        public IReadOnlyList<StatisticEntry> CollectStatistics() {
            return _statisticSet != null ? _statisticSet.Entries : NoEntries;
        }

        /// <summary>Entity definitions accept entity traits (and any trait marked for them).</summary>
        public override System.Type TraitFamily => typeof(EntityTrait);

        /// <summary>
        /// The capabilities the entity is built from: those still in the old capability list, then those held as
        /// <see cref="CapabilityTrait"/>s. Building reads this, so it does not matter which form a definition is in.
        /// </summary>
        public IReadOnlyList<EntityCapabilityDefinition> Capabilities {
            get {
                var all = new List<EntityCapabilityDefinition>(_capabilities);
                foreach (CapabilityTrait trait in GetAll<CapabilityTrait>()) {
                    if (trait.Capability != null && !all.Contains(trait.Capability)) all.Add(trait.Capability);
                }
                return all;
            }
        }

        /// <summary>The number of capabilities still in the old capability list, which the migration moves into traits.</summary>
        public int LegacyCapabilityCount => _capabilities.Count;

        /// <summary>
        /// Moves the old capability list into <see cref="CapabilityTrait"/>s, in order, and empties the list. Returns how many
        /// moved. Safe to run twice (the second run finds nothing). Used by the capability-list migration.
        /// </summary>
        public int MigrateCapabilitiesToTraits() {
            var moved = 0;
            foreach (EntityCapabilityDefinition capability in _capabilities) {
                if (capability == null) continue;
                AddTrait(new CapabilityTrait(capability));
                moved++;
            }
            _capabilities.Clear();
            return moved;
        }

        public IReadOnlyList<ComponentSpec> Components {
            get { return _components; }
        }

        public IReadOnlyList<ChildObjectSpec> ChildObjects {
            get { return _childObjects; }
        }

        /// <summary>
        /// Every SubclassSlot across every capability in this definition — what the entity-building
        /// inspector needs to offer "use existing / create new subclass" for once the structural
        /// build (see EntityBuilder) is done.
        /// </summary>
        public IEnumerable<SubclassSlot> AllSubclassSlots() {
            foreach (EntityCapabilityDefinition capability in _capabilities) {
                if (capability == null) { continue; }
                foreach (SubclassSlot slot in capability.SubclassSlots) {
                    yield return slot;
                }
            }
        }
    }
}
