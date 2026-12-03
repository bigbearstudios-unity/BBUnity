using System;
using BBUnity.Composition;
using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>What an action may hit beyond enemies.</summary>
    [TraitContract]
    public interface IHasHitPermissions {
        bool HitsAllies { get; }
        bool SelfDamage { get; }
    }

    /// <summary>
    /// What the action may hit beyond enemies. An action without it hits enemies and neutrals only (friendly fire follows the game's setting,
    /// and the user is never hurt by its own action).
    /// </summary>
    [Serializable]
    public sealed class HitPermissions : ActionTrait, IHasHitPermissions {

        [SerializeField, Tooltip("The action hurts friends at full damage whatever the friendly fire setting says (a cleave, an explosion).")]
        private bool _hitsAllies;

        [SerializeField, Tooltip("The action can hurt the one who used it (an explosion at the thrower's feet).")]
        private bool _selfDamage;

        public HitPermissions() { }

        public HitPermissions(bool hitsAllies, bool selfDamage) {
            _hitsAllies = hitsAllies;
            _selfDamage = selfDamage;
        }

        public bool HitsAllies => _hitsAllies;

        public bool SelfDamage => _selfDamage;
    }
}
