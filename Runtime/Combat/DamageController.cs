using System.Collections.Generic;
using UnityEngine;
using BBUnity.Combat.HitEffects;
using BBUnity.Combat.Reactions;
using BBUnity.Entities;
using BBUnity.Statistics;
using BBUnity.Tags;

namespace BBUnity.Combat {

    /// <summary>
    /// The receiving side of combat on an entity: takes a <see cref="HitInfo"/> through the interceptors, the mitigation steps and the
    /// damage order into the entity's statistics, then plays the hit's effects. The logic lives in the entity model's
    /// <see cref="DamageReceiver"/> (so a status effect's damage takes the same road); this component names the damage profile and
    /// plays what needs the scene. With no profile it uses the default rule, so it works with no setup. An entity with only this is a
    /// destructible crate. It needs a <see cref="PooledEffectController"/> for the effects that spawn objects (a missing one is
    /// reported, never added silently).
    /// <para>
    /// React to a hit through <c>Receiver.Hit</c> (before any damage, for knockback) and <c>Receiver.HitIntercepted</c>.
    /// </para>
    /// </summary>
    [AddComponentMenu("BBUnity/Combat/Damage Controller")]
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(PooledEffectController))]
    public class DamageController : StatisticController {

        private static readonly BBUnity.Diagnostics.LogChannel Channel = new BBUnity.Diagnostics.LogChannel("Combat");

        [SerializeField, Tooltip("The mitigation rule and how this entity looks when hit. Empty uses the default rule and shows nothing of its own.")]
        private DamageProfileDefinition _profile;

        private PooledEffectController _pooledEffects;
        private readonly List<TagDefinition> _presentTags = new List<TagDefinition>();

        /// <summary>The entity's receiver, with the profile's mitigation applied. Null when the entity has no model (no session, or no entity).</summary>
        public DamageReceiver Receiver {
            get {
                var model = Model;
                if (model == null) return null;
                var mitigation = _profile != null ? _profile.Mitigation : null;
                if (mitigation != null && model.Damage.Mitigation != mitigation) model.Damage.Mitigation = mitigation;
                return model.Damage;
            }
        }

        /// <summary>
        /// Takes a hit and plays its effects: the hit's own (the spark of the blade) then the profile's response for this entity.
        /// Returns what it did, or null when the entity has no model. An intercepted hit and damage over time play none.
        /// </summary>
        public DamageResult Receive(HitInfo hit) {
            var receiver = Receiver;
            if (receiver == null) return null;

            var result = receiver.Receive(hit);
            if (!result.Intercepted && !hit.IsIndirect) {
                PlayHitEffects(hit);
                React(hit, result);
                RunHitOutcomes(hit, result);
            }
            return result;
        }

        /// <summary>What a hit would do, changing nothing. Null when the entity has no model.</summary>
        public DamageResult Preview(HitInfo hit) {
            var receiver = Receiver;
            return receiver != null ? receiver.Preview(hit) : null;
        }

        /// <summary>A pooled spawn through this entity's <see cref="PooledEffectController"/>, which the spawned object takes the scale of. Null (with a warning) when the entity has none.</summary>
        public GameObject SpawnPooled(string name, GameObject prefab, Vector3 position) {
            if (_pooledEffects == null) _pooledEffects = GetComponent<PooledEffectController>();
            if (_pooledEffects == null) {
                Game.Log.Warning(Channel, "DamageController on '{0}' has no PooledEffectController, so '{1}' was not spawned.", gameObject.name, name);
                return null;
            }
            return _pooledEffects.Spawn(name, prefab, position);
        }

        /// <summary>Where the hit came from: the attacking entity's transform, or null when it is unknown or has no view.</summary>
        public Transform AttackerOf(in HitInfo hit) {
            Entity view;
            if (!hit.Attacker.IsNull && Game.HasSession && hit.Attacker.TryGetView(Game.Session.Identities, out view)) return view.transform;
            return null;
        }

        // The receiver's own push: the profile's most specific reaction row for this hit and for what the hit just gave the entity.
        private void React(HitInfo hit, DamageResult result) {
            if (_profile == null) return;

            var tags = Tags;
            _presentTags.Clear();
            if (tags != null) tags.CopyPresentTo(_presentTags);
            var row = _profile.Reactions.Resolve(hit.Tags, _presentTags, result.TagsAdded);
            if (row == null) return;

            Knockback.Apply(row.Knockback, hit, gameObject, AttackerOf(hit), Model, row.Scale);
        }

        // What the action does besides damage (a push of its own, a status effect), after the damage and the receiver's reaction.
        private void RunHitOutcomes(HitInfo hit, DamageResult result) {
            if (hit.Action == null || !Game.HasSession) return;
            var outcomes = hit.Action.Get<IHasOutcomes>();
            if (outcomes == null || outcomes.Outcomes.Count == 0) return;

            var session = Game.Session;
            var model = Model;
            EntityModel attacker = null;
            if (!hit.Attacker.IsNull) {
                var view = default(Entity);
                if (hit.Attacker.TryGetView(session.Identities, out view)) attacker = view.Model;
            }

            var context = new HitOutcomeContext {
                Hit = hit,
                Receiver = this,
                Attacker = AttackerOf(hit),
                Result = result,
                Self = attacker,
                Target = model,
                Source = hit.Action.Id,
                Lifetime = model != null ? model.Lifetime : null,
                Events = Game.Events,
                Random = session.Random,
                Clock = session.Clock,
                Identities = session.Identities
            };
            HitOutcomes.Run(session, outcomes.Outcomes, context);
        }

        private void PlayHitEffects(HitInfo hit) {
            var context = new HitContext(hit, this, AttackerOf(hit));
            if (hit.ActionEffects != null) hit.ActionEffects.Play(context);
            if (_profile == null) return;

            var tags = Tags;
            _presentTags.Clear();
            if (tags != null) tags.CopyPresentTo(_presentTags);
            var rule = _profile.ReceiverHitEffects.Resolve(hit.Tags, _presentTags);
            if (rule != null) rule.Effects.Play(context);
        }
    }
}
