using BBUnity.Combat.HitEffects;
using BBUnity.Combat.Reactions;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>
    /// What is purely about receiving damage, for the entities that share it (every skeleton): the mitigation rule, how the entity
    /// looks when hit and how it is pushed, by the hit's tags and the entity's own tags (Flesh, Bone). An entity with none uses the default mitigation and
    /// shows nothing of its own; the hit's own effects (the spark of the blade) play either way.
    /// </summary>
    [CreateAssetMenu(fileName = "DamageProfile_", menuName = "BBUnity/Combat/Damage Profile Definition")]
    public sealed class DamageProfileDefinition : NamedDefinition {

        [SerializeField, Tooltip("How incoming damage is shrunk. Empty uses the default rule: resistance percentages, then flat resistances, then at least 1 gets through.")]
        private MitigationDefinition _mitigation;

        [SerializeField, Tooltip("How this entity looks when hit, by the hit's tags and this entity's tags. The most specific matching row plays.")]
        private HitEffectTable _receiverHitEffects = new HitEffectTable();

        [SerializeField, Tooltip("How this entity is pushed when hit, by the hit's tags and what it just gained (Flinched). The most specific matching row pushes. No rows means hits do not push it.")]
        private HitReactionTable _reactions = new HitReactionTable();

        public MitigationDefinition Mitigation => _mitigation;

        public HitReactionTable Reactions => _reactions;

        public HitEffectTable ReceiverHitEffects => _receiverHitEffects;
    }
}
