using System;
using BBUnity.Identity;
using BBUnity.Statistics;
using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>
    /// One thing using an action spends (a resource, later an item). Polymorphic data: a game adds its own kinds. A cost never changes
    /// anything in <see cref="CanAfford"/>, so a UI can ask freely; <see cref="Spend"/> is called only after every cost of the action said yes.
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class ActionCost {

        public abstract bool CanAfford(StatisticState statistics);

        public abstract void Spend(StatisticState statistics, UniqueId source);
    }

    /// <summary>Spends an amount of a resource (mana, stamina). It can be afforded only if the resource has that much above its minimum.</summary>
    [Serializable, System.ComponentModel.DisplayName("Resource")]
    public sealed class ResourceCost : ActionCost {

        [SerializeField] private ResourceStatisticDefinition _resource;
        [SerializeField, Min(0f)] private float _amount = 10f;

        public ResourceCost() { }

        public ResourceCost(ResourceStatisticDefinition resource, float amount) {
            _resource = resource;
            _amount = amount;
        }

        public ResourceStatisticDefinition Resource => _resource;

        public float Amount => _amount;

        public override bool CanAfford(StatisticState statistics) {
            if (_resource == null) return true;
            ResourceStatistic resource;
            return statistics != null && statistics.TryGet(_resource, out resource) && resource.Current - resource.Minimum >= _amount;
        }

        public override void Spend(StatisticState statistics, UniqueId source) {
            ResourceStatistic resource;
            if (_resource != null && statistics != null && statistics.TryGet(_resource, out resource)) {
                resource.Change(-_amount, StatisticChangeKind.Spend, source);
            }
        }
    }
}
