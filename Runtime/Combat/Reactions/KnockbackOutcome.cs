using System;
using BBUnity.Conditions;
using BBUnity.Movement;
using UnityEngine;

namespace BBUnity.Combat.Reactions {

    /// <summary>Who a <see cref="KnockbackOutcome"/> pushes.</summary>
    public enum KnockbackTarget {
        /// <summary>The entity that was hit.</summary>
        Receiver,
        /// <summary>The attacker: recoil from a heavy shot, a pogo bounce after a downward strike.</summary>
        Attacker
    }

    /// <summary>
    /// An on-hit outcome that pushes the receiver (or, as recoil, the attacker) when a hit lands, after the damage. A heavy attack adds
    /// it to its <see cref="OnHitOutcomes"/>; the receiver's own push by hit strength is the <see cref="HitReactionTable"/>. A target
    /// with no <see cref="IImpulseReceiver"/> is not pushed. Needs the <see cref="HitOutcomeContext"/> a landed hit makes.
    /// </summary>
    [Serializable]
    public sealed class KnockbackOutcome : Outcome {

        [SerializeField] private KnockbackTarget _target = KnockbackTarget.Receiver;
        [SerializeField] private KnockbackSettings _settings = new KnockbackSettings();

        public KnockbackOutcome() { }

        public KnockbackOutcome(KnockbackSettings settings, KnockbackTarget target = KnockbackTarget.Receiver) {
            _settings = settings;
            _target = target;
        }

        public KnockbackTarget Target => _target;

        public KnockbackSettings Settings => _settings;

        public override void Execute(OutcomeContext context) {
            var hit = context as HitOutcomeContext;
            if (hit == null || hit.Receiver == null || _settings == null) return;

            if (_target == KnockbackTarget.Receiver) {
                Knockback.Apply(_settings, hit.Hit, hit.Receiver.gameObject, hit.Attacker, hit.Receiver.Model, 1f);
            } else if (hit.Attacker != null) {
                // Recoil: the attacker is pushed away from where it hit.
                Knockback.Apply(_settings, hit.Hit, hit.Attacker.gameObject, hit.Receiver.transform, hit.Self, 1f);
            }
        }
    }
}
