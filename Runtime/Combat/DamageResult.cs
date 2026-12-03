using System.Collections.Generic;
using BBUnity.Statistics;
using BBUnity.Tags;

namespace BBUnity.Combat {

    /// <summary>What one resource in front of the target takes of a hit.</summary>
    public readonly struct DamageAbsorption {

        public readonly ResourceStatisticDefinition Statistic;
        public readonly float Amount;

        public DamageAbsorption(ResourceStatisticDefinition statistic, float amount) {
            Statistic = statistic;
            Amount = amount;
        }
    }

    /// <summary>One mitigation step's effect on an amount, recorded in development builds for the hit trace.</summary>
    public readonly struct MitigationStepTrace {

        public MitigationStepTrace(string step, float before, float after) {
            Step = step;
            Before = before;
            After = after;
        }

        public string Step { get; }
        public float Before { get; }
        public float After { get; }
    }

    /// <summary>What a hit does to one resource: the raw and mitigated damage, what the resources in front take, what the target takes, and what is left over.</summary>
    public sealed class DamageEntryResult {

        public ResourceStatisticDefinition Target;
        public float Raw;

        /// <summary>The resistance percentage and flat amount that applied to this entry (summed from the receiver's resistances for the damage's type).</summary>
        public float ResistancePercentage;
        public float ResistanceFlat;

        /// <summary>Each mitigation step with the amount before and after. Filled in the editor and development builds only; null otherwise.</summary>
        public List<MitigationStepTrace> Steps;
        /// <summary>The damage after the mitigation steps, before the damage order.</summary>
        public float Mitigated;
        /// <summary>True if the target ignores damage while the entity has certain tags (Poise while PoiseImmune). Nothing was taken.</summary>
        public bool Immune;
        /// <summary>The resources in front of the target that take some of it, in the order they take it.</summary>
        public readonly List<DamageAbsorption> Absorbed = new List<DamageAbsorption>();
        /// <summary>What the target resource itself loses.</summary>
        public float Taken;
        /// <summary>Damage beyond what the target had left.</summary>
        public float Overkill;
    }

    /// <summary>
    /// The outcome of a hit on a defender, worked out before anything changes. <see cref="DamageController.Preview"/> returns it and
    /// <see cref="DamageController.Receive"/> applies it, so what a tooltip says is what the hit does.
    /// </summary>
    public sealed class DamageResult {

        public readonly List<DamageEntryResult> Entries = new List<DamageEntryResult>();

        /// <summary>True if an interceptor that cannot be previewed (a timed parry) might take the hit, so the numbers may not happen.</summary>
        public bool MayBeIntercepted;

        /// <summary>True if an interceptor that can be previewed takes the hit: no damage is dealt.</summary>
        public bool Intercepted;

        /// <summary>The kind of interceptor that took the hit (its type name); empty when none did.</summary>
        public string InterceptedBy = string.Empty;

        /// <summary>The tags the hit gave the receiver while it was applied (Flinched, when poise broke). Filled by <see cref="DamageReceiver.Receive"/>, empty for a preview.</summary>
        public readonly List<TagDefinition> TagsAdded = new List<TagDefinition>();
    }
}
