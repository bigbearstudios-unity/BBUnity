using UnityEngine;
using UnityEngine.UI;

using BBUnity.Controllers;
using BBUnity.Statistics;

namespace BBUnity.UI {

    /// <summary>
    /// A bar showing one of an entity's statistics (Health, Poise, Mana, ...) on a Slider.
    /// <para>
    /// With the <see cref="StatisticBarSource.Player"/> source (the HUD) it binds at runtime through
    /// PlayerController.Current rather than a serialized reference, because the Player is a prefab
    /// spawned by SessionController and a prefab can't point at scene objects (and the HUD can't point
    /// at a prefab instance that doesn't exist yet). The flow is one-way — the Player never knows the
    /// HUD exists. With the <see cref="StatisticBarSource.Owner"/> source (an enemy's health bar) it
    /// binds to the nearest StatisticController above it in the hierarchy, so a bar inside an enemy
    /// prefab shows that enemy.
    /// </para>
    ///
    /// Retries every frame until the Player (and the picked statistic on it) exists, so it
    /// doesn't depend on which of the HUD or the Player woke up first. Once bound it stops
    /// polling and just listens to the resource statistic's changes (and to its maximum moving).
    ///
    /// Binds once. If the Player is ever replaced by a new instance, this needs rebinding.
    /// </summary>
    [AddComponentMenu("BBUnity/UI/Statistic Bar")]
    public class StatisticBar : MonoBehaviour {

        private static readonly BBUnity.Diagnostics.LogChannel Channel = new BBUnity.Diagnostics.LogChannel("UI");

        [SerializeField, Tooltip("The Slider to drive. Found on this GameObject if left unassigned.")]
        private Slider _slider;

        [SerializeField, Tooltip("Whose statistic the bar shows: the Player (a HUD) or the entity this bar is part of (an enemy's bar).")]
        private StatisticBarSource _source = StatisticBarSource.Player;

        [SerializeField, Tooltip("Which resource statistic this bar shows (Health, Poise, Mana).")]
        private ResourceStatisticDefinition _statistic;

        private ResourceStatistic _boundStatistic;

        private void Awake() {
            if (_slider == null) {
                _slider = GetComponent<Slider>();
            }

            if (_slider == null) {
                Game.Log.Warning(Channel, "StatisticBar on '{0}' has no Slider assigned or found on this GameObject.", gameObject.name);
                enabled = false;
            }
        }

        private void Update() {
            if (TryBind()) {
                enabled = false;
            }
        }

        private void OnDestroy() {
            Unbind();
        }

        private void Unbind() {
            if (_boundStatistic == null) { return; }

            _boundStatistic.Changed -= OnChanged;
            _boundStatistic.Maximum.Changed -= OnMaximumChanged;
            _boundStatistic = null;
        }

        private bool TryBind() {
            if (_statistic == null) { return false; }

            StatisticController statistics = FindStatistics();
            if (statistics == null) { return false; }

            ResourceStatistic statistic = statistics.Get(_statistic);
            if (statistic == null) { return false; }

            _boundStatistic = statistic;
            _boundStatistic.Changed += OnChanged;
            _boundStatistic.Maximum.Changed += OnMaximumChanged;

            // Catch up with wherever the statistic already is — it may have moved before we subscribed.
            Show();
            return true;
        }

        private StatisticController FindStatistics() {
            if (_source == StatisticBarSource.Owner) { return GetComponentInParent<StatisticController>(); }

            PlayerController player = PlayerController.Current;
            return player != null ? player.GetComponent<StatisticController>() : null;
        }

        private void OnChanged(ResourceStatistic statistic, StatisticChange change) {
            Show();
        }

        private void OnMaximumChanged(ValueStatistic maximum, float previous, float current) {
            Show();
        }

        private void Show() {
            _slider.minValue = _boundStatistic.Minimum;
            _slider.maxValue = _boundStatistic.Maximum.Value;
            _slider.value = _boundStatistic.Current;
        }
    }

    /// <summary>Whose statistic a <see cref="StatisticBar"/> shows.</summary>
    public enum StatisticBarSource {
        /// <summary>The current Player (a HUD bar in the scene).</summary>
        Player,
        /// <summary>The entity the bar is part of: the nearest StatisticController above it in the hierarchy.</summary>
        Owner
    }
}
