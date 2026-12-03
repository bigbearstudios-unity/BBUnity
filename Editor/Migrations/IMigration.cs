namespace BBUnity.Editor.Migrations {

    /// <summary>
    /// One change to existing project data (rewrite old type names, add unique ids, convert a component). Every
    /// "migration command" in the designs implements this, so they all share a dry run, a report and a record of what
    /// has run. A migration must be safe to run twice: the second run finds nothing to change.
    /// </summary>
    public interface IMigration {

        /// <summary>A permanent id, never reused, such as <c>2.11.assign-ids</c>. The record of runs is keyed by it.</summary>
        string Id { get; }

        /// <summary>What it does, in a sentence, shown before it is applied.</summary>
        string Description { get; }

        /// <summary>
        /// Finds what needs changing and, unless <paramref name="dryRun"/>, changes it. A dry run must change nothing.
        /// Report every change, so the preview and the result read the same.
        /// </summary>
        MigrationReport Run(bool dryRun);
    }
}
