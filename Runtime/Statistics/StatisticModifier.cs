using BBUnity.Identity;
using BBUnity.Magnitudes;

namespace BBUnity.Statistics {

    /// <summary>
    /// A change to a value: an operation, an amount, the source that applied it, and an optional duration. The final value is
    /// computed in a fixed order: flat modifiers are added to the base, percent modifiers (summed) scale that, and an
    /// override replaces the result. The source is a <see cref="UniqueId"/> (the item, status effect or upgrade), not an
    /// object, so everything one source applied is removed together and can be rebuilt after loading a save.
    /// <para>
    /// The amount is a plain number, or comes from a <see cref="Magnitudes.Magnitude"/> that is resolved when the modifier is
    /// applied and again whenever the count it depends on changes (stacks or tags). A percent amount is in percentage
    /// points: 50 is +50%, -30 is -30%.
    /// </para>
    /// </summary>
    public readonly struct StatisticModifier {

        public StatisticModifier(ModifierOperation operation, float value, UniqueId source, float duration = 0f, StackingRule stacking = StackingRule.Stack) {
            Operation = operation;
            Value = value;
            Source = source;
            Duration = duration;
            Stacking = stacking;
            Magnitude = null;
            Stacks = 1;
        }

        private StatisticModifier(ModifierOperation operation, Magnitude magnitude, int stacks, UniqueId source, float duration, StackingRule stacking) {
            Operation = operation;
            Value = 0f;
            Source = source;
            Duration = duration;
            Stacking = stacking;
            Magnitude = magnitude;
            Stacks = stacks;
        }

        /// <summary>A modifier whose amount comes from a magnitude, resolved with the entity and stack count when it is applied and re-resolved when they change.</summary>
        public static StatisticModifier FromMagnitude(ModifierOperation operation, Magnitude magnitude, UniqueId source, int stacks = 1, float duration = 0f, StackingRule stacking = StackingRule.Stack) {
            return new StatisticModifier(operation, magnitude, stacks, source, duration, stacking);
        }

        public ModifierOperation Operation { get; }

        /// <summary>The amount (for a magnitude-based modifier, the amount last resolved: 0 until it is applied).</summary>
        public float Value { get; }

        public UniqueId Source { get; }

        /// <summary>Seconds of game time before it expires, or 0 for no limit.</summary>
        public float Duration { get; }

        public StackingRule Stacking { get; }

        /// <summary>Where the amount comes from, or null for a plain number.</summary>
        public Magnitude Magnitude { get; }

        /// <summary>The stack count a <see cref="Magnitudes.PerStackMagnitude"/> amount reads.</summary>
        public int Stacks { get; }

        internal StatisticModifier WithValue(float value, int stacks) {
            return new StatisticModifier(this, value, stacks);
        }

        private StatisticModifier(StatisticModifier other, float value, int stacks) {
            Operation = other.Operation;
            Value = value;
            Source = other.Source;
            Duration = other.Duration;
            Stacking = other.Stacking;
            Magnitude = other.Magnitude;
            Stacks = stacks;
        }
    }
}
