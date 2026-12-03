using UnityEngine;
using BBUnity.Statistics;

namespace BBUnity.Magnitudes {

    /// <summary>
    /// Rolls a value between two flat numbers (both included). The roll comes from the session's seeded <c>Combat</c> stream,
    /// never <c>UnityEngine.Random</c>, so a replay with the same seed gets the same damage. With no play session running
    /// (a magnitude previewed in the editor) it gives the minimum.
    /// </summary>
    [BBUnityMovedFrom(null, null, "StaticRangeDamageValue")]
    [System.Serializable, System.ComponentModel.DisplayName("Range")]
    public class RangeMagnitude : Magnitude {

        public const string Stream = "Combat";

        [SerializeField]
        private int _minimum;

        [SerializeField]
        private int _maximum;

        public RangeMagnitude() { }

        public RangeMagnitude(int minimum, int maximum) {
            _minimum = minimum;
            _maximum = maximum;
        }

        public override int Resolve(StatisticController attacker) {
            if (_minimum >= _maximum) return _minimum;

            GameSession session;
            if (!Game.TryGetSession(out session)) return _minimum;
            return session.Random.Stream(Stream).Range(_minimum, _maximum + 1);
        }
    }
}
