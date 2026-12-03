using System.Runtime.CompilerServices;

namespace BBUnity {
    /// <summary>
    /// A hash that gives the same value in every run, on every platform and in every build. Use it for every
    /// seed or id derived from a string or a key; <c>GetHashCode</c> is never stable enough for that.
    /// <para>
    /// The algorithm is 64-bit FNV-1a, and it is part of the saved-data contract: changing it changes every
    /// derived id and seed, so the golden values in the tests must never be edited to match a change.
    /// Strings are hashed as their UTF-8 bytes, so <c>Hash("a")</c> equals the published FNV-1a value.
    /// Nothing here allocates.
    /// </para>
    /// </summary>
    public static class StableHash {

        /// <summary>The hash of no input: the FNV-1a offset basis. A null string hashes to this.</summary>
        public const ulong Empty = 14695981039346656037UL;

        private const ulong Prime = 1099511628211UL;

        /// <summary>The hash of a string's UTF-8 bytes. A lone surrogate hashes as U+FFFD.</summary>
        public static ulong Hash(string value) {
            ulong hash = Empty;
            if (value == null) return hash;

            for (int i = 0; i < value.Length; i++) {
                uint c = value[i];
                if (c < 0x80) {
                    hash = Step(hash, c);
                } else if (c < 0x800) {
                    hash = Step(hash, 0xC0 | (c >> 6));
                    hash = Step(hash, 0x80 | (c & 0x3F));
                } else if (c >= 0xD800 && c <= 0xDBFF && i + 1 < value.Length && value[i + 1] >= 0xDC00 && value[i + 1] <= 0xDFFF) {
                    uint codePoint = 0x10000 + ((c - 0xD800) << 10) + (value[i + 1] - 0xDC00u);
                    i++;
                    hash = Step(hash, 0xF0 | (codePoint >> 18));
                    hash = Step(hash, 0x80 | ((codePoint >> 12) & 0x3F));
                    hash = Step(hash, 0x80 | ((codePoint >> 6) & 0x3F));
                    hash = Step(hash, 0x80 | (codePoint & 0x3F));
                } else {
                    if (c >= 0xD800 && c <= 0xDFFF) c = 0xFFFD;
                    hash = Step(hash, 0xE0 | (c >> 12));
                    hash = Step(hash, 0x80 | ((c >> 6) & 0x3F));
                    hash = Step(hash, 0x80 | (c & 0x3F));
                }
            }
            return hash;
        }

        /// <summary>The hash of a 64-bit value (its eight bytes, least significant first).</summary>
        public static ulong Hash(ulong value) {
            return Combine(Empty, value);
        }

        /// <summary>
        /// Mixes a value into a hash. The order matters: <c>Combine(Combine(a, x), y)</c> differs from
        /// <c>Combine(Combine(a, y), x)</c>. Hash a string first (<c>Combine(h, Hash(key))</c>), so that
        /// ("ab", "c") and ("a", "bc") stay different.
        /// </summary>
        public static ulong Combine(ulong hash, ulong value) {
            for (int i = 0; i < 8; i++) {
                hash = Step(hash, (uint)(value & 0xFF));
                value >>= 8;
            }
            return hash;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong Step(ulong hash, uint b) {
            return (hash ^ b) * Prime;
        }
    }
}
