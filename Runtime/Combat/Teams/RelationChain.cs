using System.Collections.Generic;
using BBUnity.Entities;

namespace BBUnity.Combat {

    /// <summary>
    /// One step of the relation chain: answers how <paramref name="a"/> stands toward <paramref name="b"/>, or says it has no opinion so
    /// the next step is asked. The faction matrix and standing tiers of the Social design plug in here.
    /// </summary>
    public interface IRelationProvider {
        bool TryGetRelation(EntityModel a, EntityModel b, out Relation relation);
    }

    /// <summary>The first step: what a status effect changed (a charm, a fear), on either entity.</summary>
    public sealed class OverrideRelationProvider : IRelationProvider {

        public bool TryGetRelation(EntityModel a, EntityModel b, out Relation relation) {
            return a.Teams.TryGetOverride(b, out relation) || b.Teams.TryGetOverride(a, out relation);
        }
    }

    /// <summary>The last step: the team matrix. Unaffiliated entities stand as <see cref="TeamRules.Unaffiliated"/>.</summary>
    public sealed class TeamRelationProvider : IRelationProvider {

        private readonly TeamRules _rules;

        public TeamRelationProvider(TeamRules rules) {
            _rules = rules;
        }

        public bool TryGetRelation(EntityModel a, EntityModel b, out Relation relation) {
            relation = _rules.Get(a.Teams.Team, b.Teams.Team);
            return true;
        }
    }

    /// <summary>
    /// How two entities stand: an ordered chain of <see cref="IRelationProvider"/>s, asked in turn until one answers. The same entity is
    /// always <see cref="Relation.Self"/>. With no answer the relation is <see cref="Relation.Neutral"/>.
    /// </summary>
    public sealed class RelationChain {

        /// <summary>Where the built-in steps sit; a pack picks an order between them.</summary>
        public const int OverrideOrder = 0;
        public const int StandingOrder = 100;
        public const int FactionOrder = 200;
        public const int TeamOrder = 1000;

        private struct Step {
            public int Order;
            public IRelationProvider Provider;
        }

        private readonly List<Step> _steps = new List<Step>();

        /// <summary>The chain with the override step then the team matrix.</summary>
        public static RelationChain Standard(TeamRules rules) {
            var chain = new RelationChain();
            chain.Add(new OverrideRelationProvider(), OverrideOrder);
            chain.Add(new TeamRelationProvider(rules), TeamOrder);
            return chain;
        }

        public int Count => _steps.Count;

        /// <summary>Adds a step. Steps with a lower order are asked first; equal orders keep the order they were added in.</summary>
        public void Add(IRelationProvider provider, int order) {
            if (provider == null) throw new System.ArgumentNullException(nameof(provider));
            var index = _steps.Count;
            while (index > 0 && _steps[index - 1].Order > order) index--;
            _steps.Insert(index, new Step { Order = order, Provider = provider });
        }

        public Relation Get(EntityModel a, EntityModel b) {
            if (ReferenceEquals(a, b)) return Relation.Self;
            foreach (var step in _steps) {
                Relation relation;
                if (step.Provider.TryGetRelation(a, b, out relation)) return relation;
            }
            return Relation.Neutral;
        }
    }
}
