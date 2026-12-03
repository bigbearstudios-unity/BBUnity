using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>
    /// A current value that lives between a minimum and a maximum, where the maximum is itself a value statistic (so
    /// modifiers can change it): health, mana, hunger, heat, a shield. Regeneration and drain (effectors) and thresholds are
    /// traits.
    /// </summary>
    [CreateAssetMenu(fileName = "Statistic_", menuName = "BBUnity/Statistics/Resource Statistic Definition")]
    public class ResourceStatisticDefinition : StatisticDefinition {

        [SerializeField, Tooltip("The lowest the current value can go.")]
        private float _minimum;

        [SerializeField, Tooltip("The maximum before any modifier. The maximum is a value statistic, so modifiers (+50 max, -20%) apply to this.")]
        private float _baseMaximum = 100f;

        [SerializeField, Tooltip("What the current value becomes when the statistic resets, which it does when an entity is built.")]
        private ResetBehavior _reset = ResetBehavior.ToMaximum;

        [SerializeField, Tooltip("What happens to the current value when the maximum changes.")]
        private MaximumChangeBehavior _onMaximumChange = MaximumChangeBehavior.ClampOnly;

        public float Minimum => _minimum;

        public float BaseMaximum => _baseMaximum;

        public ResetBehavior OnReset => _reset;

        public MaximumChangeBehavior OnMaximumChange => _onMaximumChange;
    }
}
