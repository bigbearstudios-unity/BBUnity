using System;
using BBUnity.Composition;
using BBUnity.Entities;
using BBUnity.Identity;

namespace BBUnity.StatusEffects {

    /// <summary>What a part's instance needs: the entity the effect is on and the application it belongs to.</summary>
    public sealed class StatusEffectContext {

        public StatusEffectContext(EntityModel entity, StatusEffectInstance effect) {
            Entity = entity ?? throw new ArgumentNullException(nameof(entity));
            Effect = effect ?? throw new ArgumentNullException(nameof(effect));
        }

        public EntityModel Entity { get; }

        public StatusEffectInstance Effect { get; }

        /// <summary>The effect application's id: the source for everything a part registers.</summary>
        public UniqueId Source => Effect.Id;

        public UniqueId Applier => Effect.Applier;

        public int Stacks => Effect.Stacks;

        /// <summary>The effect's strength after resistance (1 is full). Multiply any amount a part resolves by it.</summary>
        public float MagnitudeScale => Effect.MagnitudeScale;
    }

    /// <summary>
    /// One thing a status effect does. A part is <b>data</b>: its settings, shared by every application of the effect. Each
    /// application makes a <see cref="StatusEffectPartInstance"/> that does the work and holds what changes (a periodic timer). Write
    /// a new part as two small classes: this one and an instance. Register everything with <see cref="StatusEffectContext.Source"/>,
    /// and the state's one cleanup call removes it all even if the instance forgets.
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class StatusEffectPart : DataItem<StatusEffectPartInstance, StatusEffectContext> { }

    /// <summary>What one application of a part does and remembers. Override only the hooks you need.</summary>
    public abstract class StatusEffectPartInstance {

        protected StatusEffectPartInstance(StatusEffectContext context) {
            Context = context ?? throw new ArgumentNullException(nameof(context));
        }

        protected StatusEffectContext Context { get; }

        /// <summary>The effect was applied: register modifiers, tags, effectors under <see cref="StatusEffectContext.Source"/>.</summary>
        public virtual void OnApplied() { }

        /// <summary>Time passed, in the effect's clock units.</summary>
        public virtual void OnTick(float delta) { }

        /// <summary>The stack count changed. Resolve any amount that depends on it again.</summary>
        public virtual void OnStacksChanged(int stacks) { }

        /// <summary>The effect is being removed (it ended, was dispelled or the entity died). The state removes everything under the source afterwards.</summary>
        public virtual void OnRemoved() { }
    }

    /// <summary>A list of parts. It is a wrapper class (not a bare list) so one property drawer can show it with the type picker.</summary>
    [Serializable]
    public sealed class StatusEffectPartList {

        [UnityEngine.SerializeReference] private System.Collections.Generic.List<StatusEffectPart> _parts = new System.Collections.Generic.List<StatusEffectPart>();

        public System.Collections.Generic.IReadOnlyList<StatusEffectPart> Items => _parts;

        public int Count => _parts.Count;

        public void Add(StatusEffectPart part) {
            if (part == null) throw new ArgumentNullException(nameof(part));
            _parts.Add(part);
        }

        public bool Remove(StatusEffectPart part) { return _parts.Remove(part); }
    }
}
