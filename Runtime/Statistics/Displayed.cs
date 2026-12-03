using System;
using BBUnity.Localization;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>How a statistic looks to the player: a localized name, an icon, a colour and a number format. Nothing else reads it.</summary>
    [Serializable]
    public sealed class Displayed : StatisticTrait {

        [SerializeField] private LocalizedText _displayName;
        [SerializeField] private Sprite _icon;
        [SerializeField] private Color _color = Color.white;

        [SerializeField, Tooltip("A .NET number format for the value, such as 0 or 0.#.")]
        private string _format = "0";

        public LocalizedText DisplayName => _displayName;

        public Sprite Icon => _icon;

        public Color Color => _color;

        public string Format => _format;
    }
}
