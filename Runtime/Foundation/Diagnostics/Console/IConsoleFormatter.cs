using System.Collections.Generic;

namespace BBUnity.Diagnostics.Console {

    /// <summary>
    /// Turns console lines into text for the clipboard or a file. Formatters differ in how much they keep, so a pasted
    /// log can be as short as the reader needs. A formatter is a plain class: add one by implementing this and
    /// listing it in <see cref="ConsoleFormatters"/>.
    /// </summary>
    public interface IConsoleFormatter {

        /// <summary>The name shown in the Copy menu.</summary>
        string Name { get; }

        /// <summary>One line of help for the menu tooltip.</summary>
        string Description { get; }

        string Format(IReadOnlyList<ConsoleEntry> entries);
    }
}
