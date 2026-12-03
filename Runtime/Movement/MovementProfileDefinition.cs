using System.Collections.Generic;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Movement {

    /// <summary>
    /// How a body moves, as an asset (<c>Movement and Physics.md</c>): the numbers a movement controller computes with, and the body's size
    /// in world units, which level generation reads. The jump buffer is not here: it belongs to the intent layer.
    /// </summary>
    [CreateAssetMenu(menuName = "BBUnity/Movement/Movement Profile Definition", fileName = "MovementProfile")]
    public sealed class MovementProfileDefinition : NamedDefinition {

        [SerializeField] private MovementNumbers _numbers = MovementNumbers.Default;
        [SerializeField, Tooltip("The body's width and height in world units.")]
        private Vector2 _bodySize = new Vector2(1f, 2f);

        [SerializeField, Tooltip("The abilities a body with this profile starts with.")]
        private MovementAbilityList _abilities = new MovementAbilityList();

        public MovementNumbers Numbers => _numbers;
        public IReadOnlyList<MovementAbilityDefinition> Abilities => _abilities.Items;
        public Vector2 BodySize => _bodySize;

        public void AddAbility(MovementAbilityDefinition ability) {
            if (ability != null) _abilities.Items.Add(ability);
        }

        public void Configure(in MovementNumbers numbers, Vector2 bodySize) {
            _numbers = numbers;
            _bodySize = bodySize;
        }
    }
}
