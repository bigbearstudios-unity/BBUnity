using System;

namespace BBUnity.Diagnostics {
    /// <summary>
    /// A named area of logging (AI, Combat, Save, UI). Each system declares its own channels as static fields;
    /// there is no central list. Channels compare by name, ignoring case.
    /// </summary>
    public readonly struct LogChannel : IEquatable<LogChannel> {

        public LogChannel(string name) {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("A channel needs a name.", nameof(name));
            Name = name;
        }

        public string Name { get; }

        public bool Equals(LogChannel other) {
            return string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase);
        }

        public override bool Equals(object obj) {
            return obj is LogChannel other && Equals(other);
        }

        public override int GetHashCode() {
            return Name == null ? 0 : StringComparer.OrdinalIgnoreCase.GetHashCode(Name);
        }

        public override string ToString() {
            return Name ?? string.Empty;
        }
    }
}
