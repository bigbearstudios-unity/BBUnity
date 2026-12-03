using System;
using BBUnity.Combat;
using System.Collections.Generic;
using BBUnity.Entities.Building;
using BBUnity.Events;
using BBUnity.Identity;
using BBUnity.Magnitudes;
using BBUnity.Social;
using BBUnity.Statistics;
using BBUnity.StatusEffects;
using BBUnity.Tags;

namespace BBUnity.Entities {

    /// <summary>
    /// An entity as plain data: its id, its definition, its lifetime and its time scale. A GameObject view
    /// (<see cref="Entity"/>) is optional, so an entity can exist with no scene (a card, a simulated unit, a test
    /// fixture). The model is registered in the <see cref="IdentityRegistry"/> when it is created and unregistered
    /// when its lifetime ends. Later systems add their state here (tags, statistics, status effects, build, containers,
    /// lifecycle) as <c>&lt;System&gt;State</c> classes; none of them need a scene (Architecture Decisions §7).
    /// </summary>
    public sealed class EntityModel : IIdentified, ITimeScaled {

        private readonly IdentityRegistry _registry;

        /// <summary>Creates the model and registers it. <paramref name="parentLifetime"/> is the level or session lifetime that owns the entity.</summary>
        /// <exception cref="ArgumentException">The id is blank.</exception>
        /// <param name="tagRegistry">The game's tag numbering, or null for a private one (a plain test).</param>
        /// <param name="events">The game bus for tags with the bus flag, or null to publish none.</param>
        /// <param name="random">The session's random service, for a status effect's resistance roll, or null for none.</param>
        /// <param name="entities">The session's entity query to index this entity in, or null for none. The entity leaves it when its lifetime ends.</param>
        public EntityModel(UniqueId id, EntityDefinition definition, Lifetime parentLifetime, GameClock clock, IdentityRegistry registry, TagRegistry tagRegistry = null, EventBus events = null, EntityQueryService entities = null, TickService ticks = null, RandomService random = null) {
            if (!id.IsValid) throw new ArgumentException("An entity needs an id.", nameof(id));
            if (parentLifetime == null) throw new ArgumentNullException(nameof(parentLifetime));
            if (clock == null) throw new ArgumentNullException(nameof(clock));
            if (registry == null) throw new ArgumentNullException(nameof(registry));

            Id = id;
            Definition = definition;
            _registry = registry;
            Lifetime = parentLifetime.CreateChild(LifetimeKind.Entity);
            TimeScales = new TimeScaleStack(clock);
            TimeScales.BindTo(Lifetime);

            Tags = new TagState(tagRegistry ?? new TagRegistry(), id, events);
            // Permanent tags are held by the entity itself, a source that never leaves.
            if (definition != null) {
                var permanent = definition.PermanentTags.Tags;
                for (var i = 0; i < permanent.Count; i++) {
                    if (permanent[i] != null) Tags.Add(permanent[i], id);
                }
            }
            Lifetime.OnEnd(Tags.Clear);

            Statistics = new StatisticState(id, events);
            Statistics.SetMagnitudeContext(new MagnitudeContext(null, this));
            if (definition != null) Statistics.AddAll(definition.CollectStatistics());
            // A modifier that counts tags (PerTagCountMagnitude) follows the tags coming and going.
            Tags.Added += tag => Statistics.ReResolveMagnitudes();
            Tags.Removed += tag => Statistics.ReResolveMagnitudes();
            Lifetime.OnEnd(Statistics.Clear);
            if (ticks != null) Statistics.BindTicks(ticks, Lifetime, this);
            Statistics.EvaluateThresholds();

            Damage = new DamageReceiver(id, Statistics, Tags, null, events);
            Lifetime.OnEnd(Damage.Clear);

            Actions = new CombatActionState(this, events);
            Lifetime.OnEnd(Actions.Clear);
            if (ticks != null) Actions.BindTicks(ticks, Lifetime);

            StatusEffects = new StatusEffectState(this, events, random);
            Lifetime.OnEnd(StatusEffects.Clear);
            if (ticks != null) StatusEffects.BindTicks(ticks, Lifetime);

            Factions = new FactionState(FactionsOf(definition));
            Teams = new TeamState(TeamOf(definition));
            Lifetime.OnEnd(Teams.Clear);
            if (entities != null) {
                entities.Register(this);
                Lifetime.OnEnd(() => entities.Unregister(this));
            }

            if (!Lifetime.IsEnded && registry.Register(this)) Lifetime.OnEnd(() => registry.Unregister(this));
            Lifetime.OnEnd(DetachViewOnEnd);
        }

        private static IEnumerable<FactionDefinition> FactionsOf(EntityDefinition definition) {
            if (definition == null) yield break;
            foreach (var trait in definition.GetAll<Faction>()) {
                foreach (var faction in trait.Factions) yield return faction;
            }
        }

        private static TeamDefinition TeamOf(EntityDefinition definition) {
            if (definition == null) return null;
            var trait = definition.Get<IHasTeam>();
            return trait != null ? trait.Team : null;
        }

        public UniqueId Id { get; }

        /// <summary>What the entity was built from. May be null for a model made directly in code.</summary>
        public EntityDefinition Definition { get; }

        /// <summary>Ends when the entity is destroyed or its owning level or session ends. Everything the entity owns is scoped to it.</summary>
        public Lifetime Lifetime { get; }

        /// <summary>The entity's value and resource statistics, with their modifiers.</summary>
        public StatisticState Statistics { get; }

        /// <summary>
        /// The entity's way of taking a hit: its interceptors, mitigation and the damage rules. A scene's <c>DamageController</c> forwards to it, and
        /// a status effect's periodic damage goes through it, so resistances and damage order apply however the damage arrives.
        /// </summary>
        public DamageReceiver Damage { get; }

        /// <summary>The actions the entity knows, their cooldowns and the rules for using one. A scene's <c>CombatActionController</c> forwards to it.</summary>
        public CombatActionState Actions { get; }

        /// <summary>The registry the entity is in, for resolving other entities by id (a reflect finding its attacker).</summary>
        internal IdentityRegistry Identities => _registry;

        /// <summary>The entity's active status effects and the rules for applying, stacking and removing them.</summary>
        public StatusEffectState StatusEffects { get; }

        /// <summary>The team the entity fights for and how it sees others, with what a status effect changed.</summary>
        public TeamState Teams { get; }

        /// <summary>The sides the entity is on, with a run-time override.</summary>
        public FactionState Factions { get; }

        /// <summary>The entity's counted tags and their sources.</summary>
        public TagState Tags { get; }

        /// <summary>The entity's own pace on top of the global time scale (hit stop, slow effects).</summary>
        public TimeScaleStack TimeScales { get; }

        public float TimeScale => TimeScales.TimeScale;

        public bool IsAlive => !Lifetime.IsEnded;

        /// <summary>The GameObject that shows this entity, or null for a data-only entity.</summary>
        public Entity View { get; private set; }

        /// <summary>Ends the lifetime, which unregisters the model, empties its scale stack and detaches the view.</summary>
        public void Destroy() {
            Lifetime.End();
        }

        internal void SetView(Entity view) {
            View = view;
        }

        private void DetachViewOnEnd() {
            var view = View;
            View = null;
            if (view != null) view.OnModelEnded(this);
        }

        public override string ToString() {
            return "Entity " + Id + (Definition != null ? " (" + Definition.name + ")" : string.Empty);
        }
    }
}
