using System;
using BBUnity.Conditions;
using BBUnity.Combat.Delivery;
using BBUnity.Entities;
using BBUnity.Localization;
using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>
    /// Runs a <see cref="CombatActionDefinition"/> as an outcome, so anything with an outcome list can start one: a potion drunk (its action restores a
    /// resource or applies an effect), a trap that fires an arrow, a status effect that explodes when it ends, a boss phase that slams the ground. The
    /// action goes through the performer's own <see cref="CombatActionController"/>, so its costs, requirements and cooldown apply as for any use, and
    /// its delivery (or, with none, its hit on the other party) happens as usual. By default the performer is the outcome's target (the one who drinks),
    /// and it performs on itself; set the performer to the actor and the action is aimed at the other party instead (a trap that fires at the player, a
    /// bomb effect's carrier). That is who a delivery that needs a target, or an action with no delivery, lands on.
    /// <para>
    /// <see cref="Describe"/> says what the action would do now, through the damage preview, so a tooltip's numbers are the numbers the use produces.
    /// </para>
    /// </summary>
    [Serializable, System.ComponentModel.DisplayName("Perform Action")]
    public sealed class PerformAction : Outcome {

        /// <summary>Who uses the action.</summary>
        public enum Performer {
            /// <summary>The outcome's target (falling back to its actor): the one the outcome is done to.</summary>
            Target,
            /// <summary>The outcome's actor (falling back to its target): the one running it.</summary>
            Self
        }

        [SerializeField] private CombatActionDefinition _action;
        [SerializeField] private Performer _performer = Performer.Target;

        public PerformAction() { }

        public PerformAction(CombatActionDefinition action, Performer performer = Performer.Target) {
            _action = action;
            _performer = performer;
        }

        public CombatActionDefinition Action => _action;

        public Performer By => _performer;

        public override void Execute(OutcomeContext context) {
            EntityModel performer, other;
            if (!Resolve(context, out performer, out other)) return;
            Use(performer, Aimed(performer, other), context.Source);
        }

        private static readonly BBUnity.Identity.UniqueId FallbackSource = BBUnity.Identity.UniqueId.FromKey("BBUnity.PerformAction");

        /// <summary>
        /// Uses the action as <paramref name="performer"/>, against <paramref name="other"/> where a target is needed. An action the performer has not
        /// learned is known for the length of the use, on behalf of <paramref name="source"/> (the item or effect that ran it): a potion needs no lesson.
        /// False when it could not be used.
        /// </summary>
        public bool Use(EntityModel performer, EntityModel other, BBUnity.Identity.UniqueId source = default) {
            if (_action == null || performer == null || !performer.IsAlive) return false;

            var taught = !performer.Actions.Knows(_action);
            var teacher = source.IsValid ? source : FallbackSource;
            if (taught) performer.Actions.AddKnownAction(_action, teacher);
            try {
                var controller = performer.View != null ? performer.View.GetComponentInChildren<CombatActionController>() : null;
                if (controller != null) return controller.UseAction(_action, other);

                // No scene object (a data-only entity, a turn-based combatant): the costs and cooldown still apply and the action lands on the other party.
                if (!performer.Actions.TryUse(_action)) return false;
                CombatActionController.ApplyUse(performer, _action, other ?? performer, null);
                return true;
            } finally {
                if (taught) performer.Actions.RemoveAll(teacher);
            }
        }

        public override TextArguments Describe(OutcomeContext context) {
            var arguments = new TextArguments().With("action", _action != null ? _action.Name : string.Empty);
            EntityModel performer, other;
            if (_action == null || !Resolve(context, out performer, out other)) return arguments.With("damage", 0);

            var target = Aimed(performer, other);
            var hit = performer.Actions.CreateHit(_action);
            var preview = target.Damage.Preview(hit);
            var total = 0f;
            if (preview != null) {
                foreach (var entry in preview.Entries) {
                    total += entry.Taken;
                    foreach (var absorbed in entry.Absorbed) total += absorbed.Amount;
                }
            }
            return arguments.With("damage", total);
        }

        // The one the action is aimed at: the target performs on itself (it drinks the potion); the actor performs on the other party (the trap fires at the player).
        private EntityModel Aimed(EntityModel performer, EntityModel other) {
            return _performer == Performer.Self ? (other ?? performer) : performer;
        }

        private bool Resolve(OutcomeContext context, out EntityModel performer, out EntityModel other) {
            performer = null;
            other = null;
            if (context == null) return false;
            if (_performer == Performer.Target) {
                performer = context.Target ?? context.Self;
                other = performer == context.Target ? context.Self : context.Target;
            } else {
                performer = context.Self ?? context.Target;
                other = performer == context.Self ? context.Target : context.Self;
            }
            return performer != null;
        }
    }
}
