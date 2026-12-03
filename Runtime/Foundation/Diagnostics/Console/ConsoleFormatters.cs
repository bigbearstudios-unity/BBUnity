using System.Collections.Generic;

namespace BBUnity.Diagnostics.Console {

    /// <summary>The formatters the Copy menu offers, in order. The first is what the default shortcut uses.</summary>
    public static class ConsoleFormatters {

        public static IReadOnlyList<IConsoleFormatter> All { get; } = new IConsoleFormatter[] {
            new CompactConsoleFormatter(),
            new CompactConsoleFormatter(new CompactOptions {
                Name = "Failures only",
                Description = "Warnings, errors and exceptions only, with more stack frames. Repeats are counted.",
                MinimumLevel = LogLevel.Warning,
                WarningStackFrames = 2,
                ErrorStackFrames = 8,
            }),
            new FullConsoleFormatter(),
        };
    }
}
