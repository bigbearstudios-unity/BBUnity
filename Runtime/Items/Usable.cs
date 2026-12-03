using System;
using System.Collections.Generic;
using BBUnity.Combat;
using BBUnity.Combat.Reactions;
using BBUnity.Composition;
using BBUnity.Conditions;
using BBUnity.Entities;
using UnityEngine;

namespace BBUnity.Items {

    /// <summary>The contract of the <see cref="Usable"/> trait: what happens when something is used, and whether using it uses it up.</summary>
    [TraitContract]
    public interface IUsable {

        /// <summary>What using it does: a list of outcomes, one of which can be a <see cref="PerformAction"/> (a potion restores a resource, a tome teaches a feature).</summary>
        IReadOnlyList<Outcome> Outcomes { get; }

        /// <summary>True when one use takes one from the stack (a potion); false for a thing that can be used again (a key, a whistle).</summary>
        bool Consumed { get; }
    }

    /// <summary>
    /// Makes an item usable. It holds an outcome list (decision 1), so one item can do anything an outcome can: a <see cref="PerformAction"/> that runs
    /// a combat action through the user's own controller (costs and cooldown apply), a status effect, a grant. Using it does not touch the inventory:
    /// the container that holds the item takes the stack down when <see cref="Consumed"/> is set and the use ran (item containers come in Phase 10).
    /// </summary>
    [Serializable]
    public sealed class Usable : ItemTrait, IUsable {

        [SerializeReference] private List<Outcome> _outcomes = new List<Outcome>();
        [SerializeField, Tooltip("One use takes one from the stack.")] private bool _consumed = true;

        public Usable() { }

        public Usable(bool consumed, params Outcome[] outcomes) {
            _consumed = consumed;
            _outcomes = new List<Outcome>(outcomes);
        }

        public IReadOnlyList<Outcome> Outcomes => _outcomes;

        public bool Consumed => _consumed;

        /// <summary>
        /// Runs the outcomes as <paramref name="user"/>, on <paramref name="target"/> (the user when null), under <paramref name="source"/> (the item, so
        /// what the use applied can be cleaned up by it). Returns the run, which a delay inside the list keeps going on the game clock.
        /// </summary>
        public static OutcomeRunHandle Use(IUsable usable, EntityModel user, EntityModel target, BBUnity.Identity.UniqueId source) {
            if (usable == null || user == null || !Game.HasSession) return default;

            var session = Game.Session;
            var context = new OutcomeContext {
                Self = user,
                Target = target ?? user,
                Source = source,
                Lifetime = user.Lifetime,
                Events = Game.Events,
                Random = session.Random,
                Clock = session.Clock,
                Identities = session.Identities
            };
            return HitOutcomes.RunnerFor(session).Start(usable.Outcomes, context);
        }
    }
}
