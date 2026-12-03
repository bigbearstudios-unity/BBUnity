using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BBUnity.GameFlow {

    /// <summary>What a boot step can reach: the game root it is building up.</summary>
    public sealed class BootContext {
        public BootContext(GameRoot root) { Root = root; }
        public GameRoot Root { get; }
    }

    /// <summary>
    /// One step of the boot pipeline: logging, settings, content definitions, persistence, localization, UI. Steps run in
    /// order of what they require and provide, async with progress. A required step that fails shows the system error
    /// screen; an optional one logs a warning and boot continues. The pipeline that runs them arrives with the game flow
    /// (Todos 8.1); a game adds its own steps through the type index.
    /// </summary>
    [ExtensionPoint]
    public interface IBootStep {

        string Id { get; }

        /// <summary>True if a failure stops boot; false if boot can continue without the step (platform, cloud sync, telemetry).</summary>
        bool Required { get; }

        /// <summary>The ids of the capabilities that must exist before this step runs.</summary>
        IReadOnlyList<string> Requires { get; }

        /// <summary>The ids of the capabilities this step makes available.</summary>
        IReadOnlyList<string> Provides { get; }

        Task RunAsync(BootContext context, IProgress<float> progress, CancellationToken cancellation);
    }

    /// <summary>How the session being started was chosen.</summary>
    public enum SessionStartKind {
        NewGame,
        Continue,
        Load,
    }

    /// <summary>What a session start or end step can reach.</summary>
    public sealed class SessionStartContext {

        public SessionStartContext(GameSession session, SessionStartKind kind) {
            Session = session;
            Kind = kind;
        }

        public GameSession Session { get; }

        public SessionStartKind Kind { get; }
    }

    /// <summary>
    /// One step of starting a play session (starting variables, loadout, difficulty, restoring candle lights). A game adds its
    /// own. Steps declare what they require and provide and run before or after named steps; a step that fails can undo
    /// itself, so a failed start returns to the menu cleanly. The pipeline that runs them arrives with the game flow (Todos 8.1).
    /// </summary>
    [ExtensionPoint]
    public interface ISessionStartStep {

        string Id { get; }

        IReadOnlyList<string> Requires { get; }

        IReadOnlyList<string> Provides { get; }

        /// <summary>Ids of steps this one must run before.</summary>
        IReadOnlyList<string> Before { get; }

        /// <summary>Ids of steps this one must run after.</summary>
        IReadOnlyList<string> After { get; }

        /// <summary>True for the start kinds this step applies to (a step can run for a new game and not a load).</summary>
        bool AppliesTo(SessionStartKind kind);

        Task RunAsync(SessionStartContext context, IProgress<float> progress, CancellationToken cancellation);

        /// <summary>Undoes what <see cref="RunAsync"/> did, when a later step failed.</summary>
        void Undo(SessionStartContext context);
    }
}
