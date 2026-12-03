using BBUnity.Statistics;

namespace BBUnity.Magnitudes {

    /// <summary>
    /// An amount that data gives a system: a damage entry, a modifier's value, a periodic effect's amount. It is stored in
    /// [SerializeReference] fields and picked from a dropdown of the concrete types (see MagnitudeDrawer): a fixed
    /// number, a range, a statistic, a percentage of one, an amount per stack of an effect, or per tag the entity carries.
    /// Renamed from <c>DamageValue</c>. A damage hit resolves it against the *attacker's* StatisticController at the moment
    /// it lands (see CombatActionCollider), before the defender's mitigation is applied.
    /// <para>
    /// Most magnitudes read only the attacker, which is what <see cref="Resolve(StatisticController)"/> gives them. The two
    /// counted sources, <see cref="PerStackMagnitude"/> and <see cref="PerTagCountMagnitude"/>, also need the entity and the stack count, which
    /// <see cref="Resolve(in MagnitudeContext)"/> carries; the rest ignore the extra. An amount that depends on a count is
    /// resolved again by its user when that count changes (Statistics.md).
    /// </para>
    /// </summary>
    [BBUnityMovedFrom(null, null, "DamageValue")]
    [System.Serializable]
    public abstract class Magnitude {

        public abstract int Resolve(StatisticController attacker);

        /// <summary>Resolves with the entity and stack count as well. The default ignores them and reads the attacker only.</summary>
        public virtual int Resolve(in MagnitudeContext context) {
            return Resolve(context.Attacker);
        }

        /// <summary>
        /// The amount without rounding to a whole number, for a statistic modifier (+12.5%). The default is the whole-number
        /// <see cref="Resolve(in MagnitudeContext)"/>, so a magnitude that is whole by nature (a range roll) is unchanged;
        /// the ones that can hold fractions override it, and their whole-number form rounds this one.
        /// </summary>
        public virtual float ResolveFloat(in MagnitudeContext context) {
            return Resolve(context);
        }
    }
}
