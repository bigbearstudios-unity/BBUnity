using System;
using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>
    /// Binds an action to what only one entity can supply: the transform a delivery spawns from. It is the only per-entity data
    /// an action needs, so the action asset stays shared. The name is how an animation event asks for it.
    /// </summary>
    [Serializable]
    public sealed class CombatActionMount {

        [SerializeField, Tooltip("What an animation event or a state calls it (Light Attack 1).")]
        private string _name;

        [SerializeField] private CombatActionDefinition _action;

        [SerializeField, Tooltip("Where the delivery spawns. Empty uses the entity's own transform.")]
        private Transform _spawnPoint;

        [SerializeField, Tooltip("The collider prefab spawned when the action is performed. Interim: it moves to the action's Delivery trait (Todos 5.8). Empty spawns nothing.")]
        private CombatActionCollider _collider;

        public CombatActionMount() { }

        /// <summary>A mount made in code (a debug bench, a granted ability): the action, and where it spawns from (empty for the entity itself).</summary>
        public CombatActionMount(string name, CombatActionDefinition action, Transform spawnPoint = null) {
            _name = name;
            _action = action;
            _spawnPoint = spawnPoint;
        }

        public string Name => _name;

        public CombatActionCollider Collider => _collider;

        public CombatActionDefinition Action => _action;

        public Transform SpawnPoint => _spawnPoint;
    }
}
