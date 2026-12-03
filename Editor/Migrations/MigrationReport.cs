using System.Collections.Generic;

namespace BBUnity.Editor.Migrations {

    /// <summary>What a migration did, or would do in a dry run.</summary>
    public sealed class MigrationReport {

        public MigrationReport(string migrationId, bool dryRun) {
            MigrationId = migrationId;
            DryRun = dryRun;
        }

        public string MigrationId { get; }

        public bool DryRun { get; }

        /// <summary>One line per change made (or that would be made).</summary>
        public List<string> Changes { get; } = new List<string>();

        public List<string> Errors { get; } = new List<string>();

        /// <summary>True when the service did not run the migration because it is already recorded.</summary>
        public bool SkippedAlreadyApplied { get; internal set; }

        public bool Succeeded => Errors.Count == 0;

        public string Summary {
            get {
                if (SkippedAlreadyApplied) return MigrationId + ": already applied, nothing to do.";
                var verb = DryRun ? "would change" : "changed";
                var text = MigrationId + ": " + verb + " " + Changes.Count + " item(s)";
                return Errors.Count == 0 ? text + "." : text + ", " + Errors.Count + " error(s).";
            }
        }
    }
}
