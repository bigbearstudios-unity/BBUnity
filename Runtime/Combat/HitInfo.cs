using UnityEngine;

using System.Collections.Generic;
using BBUnity.Combat.HitEffects;
using BBUnity.Tags;

namespace BBUnity.Combat {

    /// <summary>
    /// A hit's raw, pre-mitigation numbers, resolved from the attacker's action (<see cref="CombatActionState.CreateHit"/>) before being
    /// handed to the defender's <see cref="DamageController"/>. The defender's mitigation applies to these before any statistic is touched,
    /// so neither side needs to know how the other is configured.
    /// </summary>
    public readonly struct HitInfo {

        /// <summary>The attacking entity, by id, so a hit survives its attacker being unloaded. Null when the hit has no entity behind it.</summary>
        public readonly BBUnity.Entities.EntityRef Attacker;

        /// <summary>The action this hit came from, or null.</summary>
        public readonly CombatActionDefinition Action;

        /// <summary>What caused the hit beyond its attacker (a status effect's definition, a reflect marker), handed to the changes it makes; or null.</summary>
        public readonly object Cause;

        /// <summary>True for damage over time (a poison tick): it hurts, but is not "a hit" to react to, so no <see cref="DamageReceiver.Hit"/> event, flinch or knockback.</summary>
        public readonly bool IsIndirect;

        /// <summary>True for a critical hit (rolled by the action's delivery from the combat random stream).</summary>
        public readonly bool IsCritical;
        public readonly IReadOnlyList<StatisticDamage> Damages;

        /// <summary>
        /// The tags of the CombatActionDefinition that produced this hit; empty if it had none.
        /// </summary>
        public readonly IReadOnlyList<TagDefinition> Tags;

        /// <summary>
        /// The effects the CombatActionDefinition behind this hit plays whenever it lands,
        /// whatever it landed on; null if it has none.
        /// </summary>
        public readonly HitEffectList ActionEffects;

        /// <summary>
        /// Where the hit made contact, in world space. Only meaningful when HasPoint is true.
        /// </summary>
        public readonly Vector3 Point;

        public readonly bool HasPoint;

        public HitInfo(IReadOnlyList<StatisticDamage> damages, IReadOnlyList<TagDefinition> tags = null, HitEffectList actionEffects = null,
                       BBUnity.Entities.EntityRef attacker = default, CombatActionDefinition action = null, bool isCritical = false, object cause = null, bool isIndirect = false)
            : this(damages, tags, actionEffects, default, false, attacker, action, isCritical, cause, isIndirect) { }

        private HitInfo(IReadOnlyList<StatisticDamage> damages, IReadOnlyList<TagDefinition> tags, HitEffectList actionEffects, Vector3 point, bool hasPoint,
                        BBUnity.Entities.EntityRef attacker, CombatActionDefinition action, bool isCritical, object cause, bool isIndirect) {
            Cause = cause;
            IsIndirect = isIndirect;
            Attacker = attacker;
            Action = action;
            IsCritical = isCritical;
            Damages = damages;
            Tags = tags ?? System.Array.Empty<TagDefinition>();
            ActionEffects = actionEffects;
            Point = point;
            HasPoint = hasPoint;
        }

        /// <summary>
        /// A copy of this hit that made contact at the given world position.
        /// </summary>
        public HitInfo WithPoint(Vector3 point) {
            return new HitInfo(Damages, Tags, ActionEffects, point, true, Attacker, Action, IsCritical, Cause, IsIndirect);
        }

        /// <summary>A copy of this hit whose damage is <paramref name="scale"/> times as much (reduced friendly fire). The same hit when the scale is 1.</summary>
        public HitInfo WithDamageScale(float scale) {
            if (Mathf.Approximately(scale, 1f)) return this;
            var scaled = new List<StatisticDamage>(Damages.Count);
            foreach (var damage in Damages) scaled.Add(new StatisticDamage(damage.Statistic, damage.Amount * scale, damage.DamageType));
            return new HitInfo(scaled, Tags, ActionEffects, Point, HasPoint, Attacker, Action, IsCritical, Cause, IsIndirect);
        }

        /// <summary>
        /// True if the CombatActionDefinition behind this hit carries the given tag, or a tag below it
        /// (a hit tagged Fire has Elemental when Fire's parent is Elemental).
        /// </summary>
        public bool HasTag(TagDefinition tag) {
            return TagQuery.Has(Tags, tag);
        }
    }
}
