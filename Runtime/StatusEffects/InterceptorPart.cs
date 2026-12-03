using System;
using System.Collections.Generic;
using BBUnity.Combat;
using BBUnity.Entities;
using BBUnity.Statistics;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.StatusEffects {

    /// <summary>What an <see cref="InterceptorPart"/> does with a hit it takes.</summary>
    public enum InterceptorMode {
        /// <summary>The hit does nothing (a block stance, an absorbing ward).</summary>
        Block,
        /// <summary>The hit does nothing to this entity, and a share of its damage goes back to the attacker.</summary>
        Reflect,
    }

    /// <summary>
    /// For as long as the effect lasts, takes hits that match instead of the entity's normal damage: a block, an absorb or a reflect. It
    /// registers an interceptor under the effect's id, so removing the effect removes it. Each hit it takes can use one of the effect's
    /// charges, so "absorbs the next 3 hits" is an effect with 3 charges. A reflected hit is never reflected again.
    /// </summary>
    [Serializable, System.ComponentModel.DisplayName("Interceptor")]
    public sealed class InterceptorPart : StatusEffectPart {

        /// <summary>The cause stamped on a reflected hit, so a reflect never answers a reflect.</summary>
        internal static readonly object Reflected = new object();

        [SerializeField] private InterceptorMode _mode = InterceptorMode.Block;
        [SerializeField, Tooltip("Lower runs first when an entity has several interceptors.")] private int _priority;
        [SerializeField, Tooltip("Only hits with these tags are taken. Empty takes every hit.")] private TagQuery _onlyFor;
        [SerializeField, Range(0f, 1f), Tooltip("Reflect only: the share of each damage sent back to the attacker.")] private float _reflectShare = 1f;
        [SerializeField, Tooltip("Each hit taken uses one of the effect's charges, which ends the effect when they run out.")] private bool _usesCharge = true;

        public InterceptorPart() { }

        public InterceptorPart(InterceptorMode mode, int priority = 0) {
            _mode = mode;
            _priority = priority;
        }

        public InterceptorMode Mode => _mode;

        public int Priority => _priority;

        public float ReflectShare => _reflectShare;

        public InterceptorPart OnlyFor(TagQuery query) {
            _onlyFor = query;
            return this;
        }

        public InterceptorPart Reflecting(float share) {
            _mode = InterceptorMode.Reflect;
            _reflectShare = share;
            return this;
        }

        public InterceptorPart WithoutCharge() {
            _usesCharge = false;
            return this;
        }

        protected override StatusEffectPartInstance Create(StatusEffectContext context) { return new Instance(context, this); }

        private sealed class Instance : StatusEffectPartInstance, IDamageInterceptor {

            private readonly InterceptorPart _data;

            public Instance(StatusEffectContext context, InterceptorPart data) : base(context) { _data = data; }

            public int Priority => _data._priority;

            // Fixed rules, no timing: a preview can ask.
            public bool CanPreview => true;

            public override void OnApplied() {
                Context.Entity.Damage.AddInterceptor(this, Context.Source);
            }

            public override void OnRemoved() {
                Context.Entity.Damage.RemoveInterceptors(Context.Source);
            }

            public bool WouldIntercept(in HitInfo hit) {
                if (Context.Effect.IsRemoved) return false;
                if (ReferenceEquals(hit.Cause, Reflected)) return false;
                return _data._onlyFor.IsEmpty || _data._onlyFor.Matches(hit.Tags);
            }

            public bool TryIntercept(in HitInfo hit) {
                if (!WouldIntercept(hit)) return false;

                if (_data._mode == InterceptorMode.Reflect) Reflect(hit);
                if (_data._usesCharge) Context.Entity.StatusEffects.ConsumeCharge(Context.Effect);
                return true;
            }

            private void Reflect(in HitInfo hit) {
                EntityModel attacker;
                if (hit.Attacker.IsNull || !hit.Attacker.TryGet(Context.Entity.Identities, out attacker)) return;

                var damages = new List<StatisticDamage>(hit.Damages.Count);
                foreach (var damage in hit.Damages) {
                    var amount = damage.Amount * _data._reflectShare;
                    if (amount > 0f) damages.Add(new StatisticDamage(damage.Statistic, amount, damage.DamageType));
                }
                if (damages.Count == 0) return;

                attacker.Damage.Receive(new HitInfo(damages, hit.Tags, null, new EntityRef(Context.Entity), hit.Action, false, Reflected));
            }
        }
    }
}
