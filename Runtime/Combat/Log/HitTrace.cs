using System.Text;
using BBUnity.Identity;
using BBUnity.Tags;

namespace BBUnity.Combat.Log {

    /// <summary>How a traced hit ended.</summary>
    public enum HitTraceOutcome {
        /// <summary>It reached the receiver and was applied.</summary>
        Landed,
        /// <summary>An interceptor took it.</summary>
        Intercepted,
        /// <summary>The team rules refused it.</summary>
        Refused
    }

    /// <summary>
    /// Why a hit did what it did, kept in the editor and development builds only (the recording is compiled out of a release build). For each
    /// statistic it names the raw amount, the resistances that applied, every mitigation step with its before and after, the resources in front that
    /// took a share, and what the target lost; and when a hit did nothing, why: the interceptor that took it, or the refusal. The Combat Debugger
    /// shows the last few for an entity, so "why did that do 3 damage?" has an answer in one click.
    /// </summary>
    public sealed class HitTrace {

        public double Time;
        public UniqueId Attacker;
        public UniqueId Receiver;
        public UniqueId Action;
        public string ActionName = string.Empty;
        public HitTraceOutcome Outcome;
        public string InterceptedBy = string.Empty;
        public HitRefusal Refusal;
        public Relation Relation;
        public bool Critical;
        public bool Indirect;
        public System.Collections.Generic.IReadOnlyList<TagDefinition> Tags;

        /// <summary>What the pipeline did, per statistic. Null for a refused hit, which never reached it.</summary>
        public DamageResult Result;

        /// <summary>The trace as readable lines.</summary>
        public string Describe() {
            var text = new StringBuilder();
            text.Append("t=").Append(Time.ToString("0.00")).Append("  ").Append(string.IsNullOrEmpty(ActionName) ? "(no action)" : ActionName);
            if (Critical) text.Append("  critical");
            if (Indirect) text.Append("  indirect");
            text.AppendLine();

            switch (Outcome) {
                case HitTraceOutcome.Refused:
                    text.Append("  refused: ").Append(Refusal).Append(" (the attacker is ").Append(Relation).AppendLine(" to the receiver)");
                    return text.ToString();
                case HitTraceOutcome.Intercepted:
                    text.Append("  intercepted by ").AppendLine(string.IsNullOrEmpty(InterceptedBy) ? "an interceptor" : InterceptedBy);
                    return text.ToString();
            }

            if (Result == null || Result.Entries.Count == 0) {
                text.AppendLine("  no damage entries (the receiver has none of the statistics the hit damages)");
                return text.ToString();
            }
            foreach (var entry in Result.Entries) {
                text.Append("  ").Append(entry.Target != null ? entry.Target.name : "?").Append(": raw ").Append(entry.Raw.ToString("0.##"));
                if (entry.Immune) { text.AppendLine(" - immune, nothing taken"); continue; }
                text.AppendLine();
                text.Append("    resistance ").Append(entry.ResistancePercentage.ToString("0.##")).Append("% and ").Append(entry.ResistanceFlat.ToString("0.##")).AppendLine(" flat");
                if (entry.Steps != null) {
                    foreach (var step in entry.Steps) text.Append("    ").Append(step.Step).Append(": ").Append(step.Before.ToString("0.##")).Append(" -> ").Append(step.After.ToString("0.##")).AppendLine();
                }
                text.Append("    mitigated ").Append(entry.Mitigated.ToString("0.##")).AppendLine();
                foreach (var absorbed in entry.Absorbed) {
                    text.Append("    ").Append(absorbed.Statistic != null ? absorbed.Statistic.name : "?").Append(" took ").Append(absorbed.Amount.ToString("0.##")).AppendLine();
                }
                text.Append("    took ").Append(entry.Taken.ToString("0.##"));
                if (entry.Overkill > 0f) text.Append(" (").Append(entry.Overkill.ToString("0.##")).Append(" beyond what it had)");
                text.AppendLine();
            }
            foreach (var tag in Result.TagsAdded) text.Append("  gave the receiver ").AppendLine(tag != null ? tag.name : "?");
            return text.ToString();
        }
    }
}
