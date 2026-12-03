using System;
using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>How hits between friends are treated when nothing more specific (the action, the team pair) decides.</summary>
    public enum FriendlyFireMode {

        /// <summary>Friends cannot hurt each other.</summary>
        Off,

        /// <summary>Friends hurt each other for a share of the damage.</summary>
        Reduced,

        /// <summary>Friends hurt each other fully.</summary>
        Full,
    }

    /// <summary>A friendly fire setting: the mode and, for <see cref="FriendlyFireMode.Reduced"/>, the share of damage that gets through.</summary>
    [Serializable]
    public struct FriendlyFireSetting {

        [SerializeField] private FriendlyFireMode _mode;

        [SerializeField, Range(0f, 1f), Tooltip("For Reduced: the share of the damage that gets through (0.5 is half).")]
        private float _share;

        public FriendlyFireSetting(FriendlyFireMode mode, float share = 1f) {
            _mode = mode;
            _share = Mathf.Clamp01(share);
        }

        public static FriendlyFireSetting Off => new FriendlyFireSetting(FriendlyFireMode.Off, 0f);

        public static FriendlyFireSetting Full => new FriendlyFireSetting(FriendlyFireMode.Full, 1f);

        public static FriendlyFireSetting Reduced(float share) { return new FriendlyFireSetting(FriendlyFireMode.Reduced, share); }

        public FriendlyFireMode Mode => _mode;

        /// <summary>The share of damage a friendly hit does: 0 for Off, the share for Reduced, 1 for Full.</summary>
        public float Scale {
            get {
                switch (_mode) {
                    case FriendlyFireMode.Off: return 0f;
                    case FriendlyFireMode.Reduced: return Mathf.Clamp01(_share);
                    default: return 1f;
                }
            }
        }
    }
}
