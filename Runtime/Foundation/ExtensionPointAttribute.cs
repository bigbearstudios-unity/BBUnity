using System;

namespace BBUnity {
    /// <summary>
    /// Marks a base class or interface as an extension point: a place where the game finds every implementation at
    /// runtime (save sections, console commands, providers). The editor writes the implementations of each extension
    /// point into a generated <c>TypeIndex.g.cs</c> in the assembly that holds them, and <see cref="TypeIndex"/> is the
    /// only way to find them in a build. <c>TypeCache</c> is editor-only and is never used for this at runtime.
    /// Not inherited: an interface that extends an extension point is not itself one.
    /// </summary>
    [AttributeUsage(AttributeTargets.Interface | AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class ExtensionPointAttribute : Attribute {

        /// <summary>
        /// Whether every implementation must have a parameterless constructor, so the index can create it. A type
        /// without one is reported as an error when the index is built, instead of failing at runtime. Default true.
        /// </summary>
        public bool RequiresDefaultConstructor { get; set; } = true;
    }
}
