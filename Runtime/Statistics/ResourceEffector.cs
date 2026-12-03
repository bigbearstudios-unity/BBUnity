using System;
using BBUnity.Composition;

namespace BBUnity.Statistics {

    /// <summary>
    /// Something that acts on a resource's current value as game time passes: regeneration, drain, a delayed refill. It is
    /// data only (an asset holds one and many entities share it), so it keeps no state: each resource asks it for a
    /// <see cref="ResourceEffectorInstance"/> that holds the timers and does the work (<see cref="DataItem{TInstance, TContext}"/>).
    /// A new kind of effect is a new subclass of this and a new subclass of the instance.
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class ResourceEffector : DataItem<ResourceEffectorInstance, ResourceStatistic> {
    }

    /// <summary>One effector acting on one resource: its timers, and the tick that applies it.</summary>
    public abstract class ResourceEffectorInstance {

        protected ResourceEffectorInstance(ResourceStatistic resource) {
            Resource = resource ?? throw new ArgumentNullException(nameof(resource));
        }

        protected ResourceStatistic Resource { get; }

        /// <summary>Called with the game time that passed for the entity (never negative, never zero).</summary>
        public abstract void Tick(float deltaTime);
    }
}
