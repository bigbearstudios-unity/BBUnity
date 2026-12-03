using System;
using BBUnity.Movement;
using BBUnity.Statistics;
using UnityEngine;

namespace BBUnity.Combat.Reactions {

    /// <summary>Which way a knockback pushes.</summary>
    public enum KnockbackDirection {
        /// <summary>Straight away from the attacker along the ground: the side the attacker was on, never the way the receiver faces.</summary>
        AwayFromSource,
        /// <summary>From the attacker towards the receiver in the plane, up or down included (the line of the swing or shot).</summary>
        AlongHit,
        /// <summary>Away from the point of contact (an explosion's centre), in the plane.</summary>
        FromAreaCentre,
        /// <summary>A fixed direction, whoever hit.</summary>
        Fixed,
        /// <summary>Straight up: a launch.</summary>
        Up
    }

    /// <summary>
    /// How hard and which way a hit pushes. Shared by the on-hit <see cref="KnockbackOutcome"/> and the receiver's
    /// <see cref="HitReactionTable"/>. <see cref="TryBuild"/> turns it into an <see cref="Impulse"/>; it needs no scene, so it is tested alone.
    /// </summary>
    [Serializable]
    public sealed class KnockbackSettings {

        [SerializeField] private KnockbackDirection _direction = KnockbackDirection.AwayFromSource;
        [SerializeField, Tooltip("The direction for Fixed (it is normalised).")] private Vector2 _fixedDirection = Vector2.right;
        [SerializeField, Min(0f), Tooltip("How far the receiver is pushed, in units, before any scaling.")] private float _distance = 1f;
        [SerializeField, Min(0f), Tooltip("A small pop upwards on top of the push, in units, so a ground hit leaves the floor. 0 for none.")] private float _lift;
        [SerializeField, Min(0f), Tooltip("How long the push lasts, in seconds. The receiver's own movement stands aside for this long. 0 disables the push.")] private float _duration = 0.25f;
        [SerializeField, Tooltip("The fraction of the distance covered (Y, 0 to 1) over normalised time (X, 0 to 1). Must run from (0,0) to (1,1). Empty is a cubic ease-out: a fast burst that slows to a stop.")] private AnimationCurve _curve = new AnimationCurve(new Keyframe(0f, 0f, 0f, 3f), new Keyframe(1f, 1f, 0f, 0f));
        [SerializeField, Tooltip("Push: the receiver's resistance shrinks it. Launch: a fixed arc that ignores resistance.")] private ImpulseMode _mode = ImpulseMode.Push;
        [SerializeField, Tooltip("The receiver's resistance (a value statistic, 0 to 1: 0 is pushed fully, 1 not at all; a heavy boss is near 1). Empty means none.")] private ValueStatisticDefinition _resistance;
        [SerializeField, Tooltip("When set, the push is scaled by how much damage the hit dealt to this statistic (Poise: heavy hits shove further). Empty means no scaling.")] private StatisticDefinition _scaledBy;
        [SerializeField, Min(0f), Tooltip("The damage to the scaling statistic that gives exactly the distance above. 0 disables scaling.")] private float _referenceDamage = 20f;
        [SerializeField, Min(0f), Tooltip("The least the scaling can make the push, as a share of the distance.")] private float _minimumScale = 0.5f;
        [SerializeField, Min(0f), Tooltip("The most the scaling can make the push, as a share of the distance.")] private float _maximumScale = 1.5f;

        public KnockbackSettings() { }

        public KnockbackSettings(float distance, float duration, KnockbackDirection direction = KnockbackDirection.AwayFromSource, float lift = 0f, ImpulseMode mode = ImpulseMode.Push) {
            _distance = distance;
            _duration = duration;
            _direction = direction;
            _lift = lift;
            _mode = mode;
        }

        public KnockbackDirection Direction => _direction;
        public float Distance => _distance;
        public float Lift => _lift;
        public float Duration => _duration;
        public ImpulseMode Mode => _mode;
        public ValueStatisticDefinition Resistance => _resistance;
        public StatisticDefinition ScaledBy => _scaledBy;

        /// <summary>Scales the push by the damage dealt to a statistic: <paramref name="reference"/> damage gives the whole distance, clamped to the range.</summary>
        public KnockbackSettings ScaledByDamage(ResourceStatisticDefinition statistic, float reference, float minimum = 0.5f, float maximum = 1.5f) {
            _scaledBy = statistic;
            _referenceDamage = reference;
            _minimumScale = minimum;
            _maximumScale = maximum;
            return this;
        }

        /// <summary>Gives the receiver a resistance statistic.</summary>
        public KnockbackSettings ResistedBy(ValueStatisticDefinition resistance) {
            _resistance = resistance;
            return this;
        }

        public KnockbackSettings WithCurve(AnimationCurve curve) {
            _curve = curve;
            return this;
        }

        public KnockbackSettings WithFixedDirection(Vector2 direction) {
            _fixedDirection = direction;
            return this;
        }

        /// <summary>
        /// The impulse this settings gives a receiver, or false when there is no push (no distance and no lift, no duration, or a resistance of 1).
        /// </summary>
        /// <param name="hit">The hit; its damages feed the scaling and its contact point the area centre.</param>
        /// <param name="receiverPosition">Where the receiver is.</param>
        /// <param name="sourcePosition">Where the push comes from (the attacker), or null when it is unknown.</param>
        /// <param name="facing">+1 or -1: the way the receiver faces, used only when the source is level with it.</param>
        /// <param name="receiverStatistics">The receiver's statistics, for its resistance; null reads none.</param>
        /// <param name="scale">An extra share from the receiver's reaction row (a statue takes none).</param>
        public bool TryBuild(in HitInfo hit, Vector2 receiverPosition, Vector2? sourcePosition, float facing, StatisticState receiverStatistics, float scale, out Impulse impulse) {
            impulse = default;
            if (_duration <= 0f || scale <= 0f) return false;
            if (_distance <= 0f && _lift <= 0f) return false;

            var direction = DirectionFor(hit, receiverPosition, sourcePosition, facing);

            var share = scale;
            if (_scaledBy != null && _referenceDamage > 0f) {
                var dealt = 0f;
                for (var i = 0; i < hit.Damages.Count; i++) {
                    if (hit.Damages[i].Statistic == _scaledBy) dealt += hit.Damages[i].Amount;
                }
                share *= Mathf.Clamp(dealt / _referenceDamage, _minimumScale, _maximumScale);
            }

            if (_mode == ImpulseMode.Push && _resistance != null && receiverStatistics != null) {
                ValueStatistic resistance;
                if (receiverStatistics.TryGet(_resistance, out resistance)) share *= 1f - Mathf.Clamp01(resistance.Value);
            }
            if (share <= 0f) return false;

            var displacement = direction * _distance * share + Vector2.up * _lift * share;
            impulse = new Impulse(displacement, _duration, _curve, _mode);
            return true;
        }

        private Vector2 DirectionFor(in HitInfo hit, Vector2 receiver, Vector2? source, float facing) {
            switch (_direction) {
                case KnockbackDirection.Up:
                    return Vector2.up;
                case KnockbackDirection.Fixed:
                    return _fixedDirection.sqrMagnitude > 0f ? _fixedDirection.normalized : Vector2.right;
                case KnockbackDirection.FromAreaCentre: {
                    Vector2? centre = hit.HasPoint ? (Vector2)hit.Point : source;
                    return Away(receiver, centre, facing);
                }
                case KnockbackDirection.AlongHit:
                    return Away(receiver, source, facing);
                default: {
                    if (!source.HasValue) return new Vector2(Side(facing), 0f);
                    var diff = receiver.x - source.Value.x;
                    return new Vector2(Mathf.Approximately(diff, 0f) ? Side(facing) : Mathf.Sign(diff), 0f);
                }
            }
        }

        private static Vector2 Away(Vector2 receiver, Vector2? from, float facing) {
            if (!from.HasValue) return new Vector2(Side(facing), 0f);
            var diff = receiver - from.Value;
            return diff.sqrMagnitude > 1e-6f ? diff.normalized : new Vector2(Side(facing), 0f);
        }

        private static float Side(float facing) {
            return facing < 0f ? -1f : 1f;
        }
    }
}
