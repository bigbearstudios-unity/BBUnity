using System;
using BBUnity.Composition;
using BBUnity.Entities;
using BBUnity.Events;
using BBUnity.Identity;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>What a reaction may read and use when its threshold fires.</summary>
    public readonly struct StatisticThresholdContext {

        public StatisticThresholdContext(EntityModel entity, EventBus events, UniqueId owner, ResourceStatistic resource, StatisticThreshold threshold, UniqueId source, StatisticChange change, bool hasChange) {
            Entity = entity;
            Events = events;
            Owner = owner;
            Resource = resource;
            Threshold = threshold;
            Source = source;
            Change = change;
            HasChange = hasChange;
        }

        /// <summary>The entity the statistics belong to, or null for statistics that are not part of an entity.</summary>
        public EntityModel Entity { get; }

        /// <summary>The game bus, or null.</summary>
        public EventBus Events { get; }

        /// <summary>The entity's id.</summary>
        public UniqueId Owner { get; }

        public ResourceStatistic Resource { get; }

        public StatisticThreshold Threshold { get; }

        /// <summary>An id that belongs to this threshold on this entity, to give tags and effects so they can be taken back.</summary>
        public UniqueId Source { get; }

        /// <summary>The change that fired the threshold (its cause is passed on), when there was one.</summary>
        public StatisticChange Change { get; }

        public bool HasChange { get; }
    }

    /// <summary>
    /// What happens when a threshold fires, and (for one that holds) when it stops holding. A reaction is data, shared by every
    /// entity that uses the asset; the doing lives in the <see cref="StatisticThresholdReactionInstance"/> made for each
    /// threshold on each resource. Death and Respawn and Status Effects fill in the two reactions that are still stubs; a game
    /// adds its own as a subclass of this and a subclass of the instance.
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class StatisticThresholdReaction : DataItem<StatisticThresholdReactionInstance, ResourceStatistic> {

        /// <summary>A problem the reaction has with how it is set up, or null. The thresholds trait reports it as a validation warning.</summary>
        public virtual string Problem => null;
    }

    /// <summary>One reaction on one threshold of one resource: what it does when the threshold fires, and what it undoes.</summary>
    public abstract class StatisticThresholdReactionInstance {

        public abstract void Reached(in StatisticThresholdContext context);

        /// <summary>Called when a level condition stops holding. Most reactions have nothing to undo.</summary>
        public virtual void Left(in StatisticThresholdContext context) { }

        /// <summary>Called when an accumulating condition is reset, so what it gave (a tag) can be taken back. Most reactions have nothing to release.</summary>
        public virtual void Released(in StatisticThresholdContext context) { }
    }

    /// <summary>Publishes <see cref="StatisticThresholdReached"/> on the game bus (and <see cref="StatisticThresholdLeft"/> when it stops holding).</summary>
    [BBUnityMovedFrom(null, null, "ThresholdRaiseEvent")]
    [Serializable, System.ComponentModel.DisplayName("Raise Event")]
    public sealed class StatisticThresholdRaiseEvent : StatisticThresholdReaction {

        [SerializeField, Tooltip("Also publish when a condition that holds stops holding.")]
        private bool _alsoWhenLeft;

        public StatisticThresholdRaiseEvent() { }

        public StatisticThresholdRaiseEvent(bool alsoWhenLeft) { _alsoWhenLeft = alsoWhenLeft; }

        protected override StatisticThresholdReactionInstance Create(ResourceStatistic resource) {
            return new Instance(_alsoWhenLeft);
        }

        private sealed class Instance : StatisticThresholdReactionInstance {

            private readonly bool _alsoWhenLeft;

            public Instance(bool alsoWhenLeft) { _alsoWhenLeft = alsoWhenLeft; }

            public override void Reached(in StatisticThresholdContext context) {
                if (context.Events != null) context.Events.Publish(new StatisticThresholdReached(context.Owner, context.Resource.Definition, context.Threshold.Name, context.Change));
            }

            public override void Left(in StatisticThresholdContext context) {
                if (_alsoWhenLeft && context.Events != null) context.Events.Publish(new StatisticThresholdLeft(context.Owner, context.Resource.Definition, context.Threshold.Name, context.Change));
            }
        }
    }

    /// <summary>
    /// Gives the entity a tag while the condition holds and takes it back when it stops (<c>Staggered</c> while Poise is at its
    /// minimum). The tag is counted by source, so other sources of the same tag are not disturbed. With a condition that does not
    /// hold (accumulated change) the tag is given and stays until something else removes it.
    /// </summary>
    [BBUnityMovedFrom(null, null, "ThresholdGrantTag")]
    [Serializable, System.ComponentModel.DisplayName("Grant Tag")]
    public sealed class StatisticThresholdGrantTag : StatisticThresholdReaction {

        [SerializeField] private TagDefinition _tag;

        public StatisticThresholdGrantTag() { }

        public StatisticThresholdGrantTag(TagDefinition tag) { _tag = tag; }

        public TagDefinition Tag => _tag;

        public override string Problem => _tag == null ? "'Grant Tag' has no tag." : null;

        protected override StatisticThresholdReactionInstance Create(ResourceStatistic resource) {
            return new Instance(_tag);
        }

        private sealed class Instance : StatisticThresholdReactionInstance {

            private readonly TagDefinition _tag;

            public Instance(TagDefinition tag) { _tag = tag; }

            public override void Reached(in StatisticThresholdContext context) {
                if (_tag != null && context.Entity != null) context.Entity.Tags.Add(_tag, context.Source);
            }

            public override void Left(in StatisticThresholdContext context) {
                if (_tag != null && context.Entity != null) context.Entity.Tags.Remove(_tag, context.Source);
            }

            public override void Released(in StatisticThresholdContext context) {
                if (_tag != null && context.Entity != null) context.Entity.Tags.Remove(_tag, context.Source);
            }
        }
    }

    /// <summary>
    /// Applies a status effect to the entity when the threshold is reached ("Starving" at low hunger, "Enraged" below a quarter of
    /// health). The entity is the applier. The effect ends by its own rules (a duration, a condition); a threshold that should end it
    /// when the condition stops can use an effect with an "ends when" condition.
    /// </summary>
    [BBUnityMovedFrom(null, null, "ThresholdApplyStatusEffect")]
    [Serializable, System.ComponentModel.DisplayName("Apply Status Effect")]
    public sealed class StatisticThresholdApplyStatusEffect : StatisticThresholdReaction {

        [SerializeField] private StatusEffects.StatusEffectDefinition _effect;

        public StatisticThresholdApplyStatusEffect() { }

        public StatisticThresholdApplyStatusEffect(StatusEffects.StatusEffectDefinition effect) { _effect = effect; }

        public StatusEffects.StatusEffectDefinition Effect => _effect;

        public override string Problem => _effect == null ? "'Apply Status Effect' has no status effect, so it does nothing." : null;

        protected override StatisticThresholdReactionInstance Create(ResourceStatistic resource) {
            return new Instance(_effect);
        }

        private sealed class Instance : StatisticThresholdReactionInstance {

            private readonly StatusEffects.StatusEffectDefinition _effect;

            public Instance(StatusEffects.StatusEffectDefinition effect) { _effect = effect; }

            public override void Reached(in StatisticThresholdContext context) {
                if (_effect == null || context.Entity == null) return;
                context.Entity.StatusEffects.Apply(_effect, context.Owner);
            }
        }
    }

    /// <summary>
    /// Stub: kills the entity, crediting the change's cause. It does nothing until Death and Respawn exists (Todos Phase 7),
    /// which publishes the death from here; the type and its place in a threshold are settled now.
    /// </summary>
    [BBUnityMovedFrom(null, null, "ThresholdDie")]
    [Serializable, System.ComponentModel.DisplayName("Die (not yet available)")]
    public sealed class StatisticThresholdDie : StatisticThresholdReaction {

        public override string Problem => "'Die' does nothing until Death and Respawn is built.";

        protected override StatisticThresholdReactionInstance Create(ResourceStatistic resource) {
            return new Instance();
        }

        private sealed class Instance : StatisticThresholdReactionInstance {
            public override void Reached(in StatisticThresholdContext context) { }
        }
    }

    /// <summary>A statistic threshold fired. Published on the game bus by the Raise Event reaction, and raised locally by <see cref="StatisticState"/> for every threshold that fires.</summary>
    public readonly struct StatisticThresholdReached : IGameEvent {

        public StatisticThresholdReached(UniqueId entity, StatisticDefinition statistic, string threshold, StatisticChange change) {
            Entity = entity;
            Statistic = statistic;
            Threshold = threshold;
            Change = change;
        }

        public UniqueId Entity { get; }

        public StatisticDefinition Statistic { get; }

        /// <summary>The threshold's name, as written in the definition.</summary>
        public string Threshold { get; }

        /// <summary>The change that fired it, with its cause (empty when time or the start of the entity fired it).</summary>
        public StatisticChange Change { get; }
    }

    /// <summary>A threshold whose condition holds stopped holding.</summary>
    public readonly struct StatisticThresholdLeft : IGameEvent {

        public StatisticThresholdLeft(UniqueId entity, StatisticDefinition statistic, string threshold, StatisticChange change) {
            Entity = entity;
            Statistic = statistic;
            Threshold = threshold;
            Change = change;
        }

        public UniqueId Entity { get; }

        public StatisticDefinition Statistic { get; }

        public string Threshold { get; }

        public StatisticChange Change { get; }
    }
}
