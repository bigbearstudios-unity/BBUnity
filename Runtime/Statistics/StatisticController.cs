using UnityEngine;
using BBUnity.Entities;
using BBUnity.Tags;

namespace BBUnity.Statistics {

    /// <summary>
    /// The scene's way into an entity's statistics. The statistics themselves live in the entity's model
    /// (<see cref="EntityModel.Statistics"/>), built from its definition; this component finds the model through the
    /// <see cref="Entity"/> on the same GameObject and reads it, so game code and combat ask one place. It holds no
    /// statistics of its own and does not tick them (the model ticks itself).
    /// <para>
    /// With no <see cref="Entity"/>, or no running session, there is no model and every read gives zero or nothing.
    /// </para>
    /// See <see cref="BBUnity.Input.InputController"/> for the rationale behind this execution order value and an
    /// important caveat about it not being inherited by concrete subclasses (e.g. DamageController).
    /// </summary>
    [AddComponentMenu("BBUnity/Statistics/Statistic Controller")]
    [DefaultExecutionOrder(10)]
    public class StatisticController : EntityController {

        private Entity _entity;

        protected virtual void Awake() { }

        /// <summary>The entity this controller reads, or null if the GameObject has none.</summary>
        public Entity Entity {
            get {
                if (_entity == null) _entity = GetComponent<Entity>();
                return _entity;
            }
        }

        /// <summary>The entity's model, created now if it is due and not yet made. Null with no entity or no session.</summary>
        public EntityModel Model {
            get {
                var entity = Entity;
                return entity != null ? entity.EnsureModel() : null;
            }
        }

        /// <summary>The entity's statistics, or null when it has no model.</summary>
        public StatisticState Statistics {
            get {
                var model = Model;
                return model != null ? model.Statistics : null;
            }
        }

        /// <summary>The entity's tags, or null when it has no model.</summary>
        public TagState Tags {
            get {
                var model = Model;
                return model != null ? model.Tags : null;
            }
        }

        /// <summary>The entity's resource statistic for a definition, or null if it has none.</summary>
        public ResourceStatistic Get(ResourceStatisticDefinition definition) {
            var state = Statistics;
            ResourceStatistic found;
            return state != null && state.TryGet(definition, out found) ? found : null;
        }

        /// <summary>The entity's value statistic for a definition, or null if it has none.</summary>
        public ValueStatistic Get(ValueStatisticDefinition definition) {
            var state = Statistics;
            ValueStatistic found;
            return state != null && state.TryGet(definition, out found) ? found : null;
        }

        /// <summary>
        /// The statistic's number right now: a resource's current amount or a value statistic's final value. Zero if the
        /// entity has no such statistic.
        /// </summary>
        public float ValueOf(StatisticDefinition definition) {
            var resource = definition as ResourceStatisticDefinition;
            if (resource != null) {
                var statistic = Get(resource);
                return statistic != null ? statistic.Current : 0f;
            }
            var value = definition as ValueStatisticDefinition;
            if (value != null) {
                var statistic = Get(value);
                return statistic != null ? statistic.Value : 0f;
            }
            return 0f;
        }
    }
}
