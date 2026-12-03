using System.Collections.Generic;
using BBUnity.Identity;

namespace BBUnity.Composition {

    /// <summary>
    /// Something a pack or a game adds to an existing table or list without replacing it. It names the target, an order
    /// for when several contributions add to the same target, a conflict policy, and its entries. The target says what
    /// the entry type is.
    /// </summary>
    public interface IContribution<TEntry> {

        /// <summary>The contribution's own id. The last tie-break in the merge order.</summary>
        UniqueId Id { get; }

        /// <summary>The definition this adds to (a loot table, a shop's offers, a menu).</summary>
        UniqueId TargetId { get; }

        /// <summary>Where it came from: the base game or a pack id.</summary>
        string Source { get; }

        /// <summary>Lower orders merge first.</summary>
        int Order { get; }

        ConflictPolicy Policy { get; }

        IReadOnlyList<TEntry> Entries { get; }
    }
}
