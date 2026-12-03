using System;
using System.Collections.Generic;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>
    /// Puts a resource in front of others for damage (a shield takes a hit before health does). It names the resources it stands in
    /// front of, how much of a hit it takes, and optionally which hits (a resource that only takes Fire). Damage aimed at one of those
    /// resources goes to this one first, up to what it has, and the rest carries on. Lower orders are damaged first when several stand
    /// in front. Combat reads it; Statistics only holds it. The framework has no "shield": a game names the resource.
    /// </summary>
    [Serializable]
    public sealed class DamageOrder : StatisticTrait {

        [SerializeField, Tooltip("Lower orders take damage first when several resources stand in front of the same one.")]
        private int _order;

        [SerializeField, Tooltip("The resources this one stands in front of (usually Health). Damage aimed at them reaches this resource first.")]
        private List<ResourceStatisticDefinition> _inFrontOf = new List<ResourceStatisticDefinition>();

        [SerializeField, Range(0f, 1f), Tooltip("The share of a hit this resource takes, up to what it has. The rest carries on. 1 takes all of it.")]
        private float _absorption = 1f;

        [SerializeField, Tooltip("Only hits with these tags are taken. Empty takes every hit.")]
        private TagQuery _onlyFor;

        public DamageOrder() { }

        public DamageOrder(int order) {
            _order = order;
        }

        public DamageOrder(int order, params ResourceStatisticDefinition[] inFrontOf) {
            _order = order;
            _inFrontOf.AddRange(inFrontOf);
        }

        public int Order => _order;

        public IReadOnlyList<ResourceStatisticDefinition> InFrontOf => _inFrontOf;

        /// <summary>The share of a hit taken, 0 to 1.</summary>
        public float Absorption => _absorption;

        /// <summary>The hits this takes; empty takes all.</summary>
        public TagQuery OnlyFor => _onlyFor;

        public DamageOrder WithAbsorption(float absorption) {
            _absorption = absorption;
            return this;
        }

        public DamageOrder OnlyForHits(TagQuery query) {
            _onlyFor = query;
            return this;
        }
    }
}
