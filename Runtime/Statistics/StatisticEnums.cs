namespace BBUnity.Statistics {

    /// <summary>Whether a statistic holds whole numbers or fractions. Both are stored as <c>float</c>; whole-number statistics round their final value once.</summary>
    public enum NumberKind {
        Int,
        Float,
    }

    /// <summary>How a final value rounds (the <see cref="Rounded"/> trait). Whole-number statistics use <see cref="Nearest"/> when they have no trait.</summary>
    public enum RoundingMode {
        /// <summary>To the nearest, halves away from zero (2.5 gives 3, -2.5 gives -3).</summary>
        Nearest,
        Floor,
        Ceiling,
        /// <summary>Drops the fraction (2.9 gives 2, -2.9 gives -2).</summary>
        TowardZero,
    }

    /// <summary>What a resource's current value becomes when the statistic is reset (at the start of an entity's life, or on request).</summary>
    public enum ResetBehavior {
        ToMaximum,
        ToMinimum,
        ToZero,
    }

    /// <summary>What happens to a resource's current value when its maximum changes.</summary>
    public enum MaximumChangeBehavior {
        /// <summary>Lowering the maximum pulls the current value down to it; raising leaves the current value alone (today's behaviour).</summary>
        ClampOnly,
        /// <summary>The current value keeps its fraction of the range (half full stays half full).</summary>
        KeepFraction,
        /// <summary>A rise in the maximum raises the current value by the same amount; a fall pulls it down to the new maximum.</summary>
        FillWithGain,
    }

    /// <summary>How a modifier changes a value.</summary>
    public enum ModifierOperation {
        /// <summary>Added to the base.</summary>
        Flat,
        /// <summary>A percentage of base plus flat, all percentages summed (+50 is half as much again, -30 is a third less).</summary>
        Percent,
        /// <summary>Replaces the result. If several apply, the one added last wins.</summary>
        Override,
    }

    /// <summary>What a new modifier does when one from the same source and operation is already on the statistic.</summary>
    public enum StackingRule {
        /// <summary>Both apply.</summary>
        Stack,
        /// <summary>The new one replaces the old.</summary>
        ReplaceSameSource,
        /// <summary>Only the one with the larger magnitude stays.</summary>
        HighestWins,
        /// <summary>The old one stays and its duration starts again.</summary>
        RefreshDuration,
    }

    /// <summary>Why a statistic changed. Thresholds and the regeneration delay read it, and so does killer credit.</summary>
    public enum StatisticChangeKind {
        Damage,
        Spend,
        Restore,
        Effect,
        Set,
    }
}

namespace BBUnity.Statistics {

    /// <summary>A set of <see cref="StatisticChangeKind"/>s, for a condition that only counts some kinds of change.</summary>
    [System.Flags]
    public enum StatisticChangeKinds {
        None = 0,
        Damage = 1 << 0,
        Spend = 1 << 1,
        Restore = 1 << 2,
        Effect = 1 << 3,
        Set = 1 << 4,
    }

    /// <summary>What a <see cref="StatisticThresholdCondition"/> says after looking at a change or at the passing of time.</summary>
    public enum StatisticThresholdSignal {
        None,
        /// <summary>The condition became true (or, for an accumulating one, was reached).</summary>
        Reached,
        /// <summary>A condition that holds stopped holding.</summary>
        Left,
    }
}
