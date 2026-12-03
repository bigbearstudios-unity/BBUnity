using System;
using System.Collections.Generic;

namespace BBUnity.Editor.Migrations {

    /// <summary>
    /// The order migrations run in. The moved-types rewrite comes first, so no later migration opens and saves an asset that still holds
    /// old type names. The rest go by id, with each run of digits compared as a number: 6.5 runs before 6.10.
    /// </summary>
    public sealed class MigrationIdComparer : IComparer<string> {

        public static readonly MigrationIdComparer Default = new MigrationIdComparer();

        public int Compare(string a, string b) {
            if (a == null || b == null) return string.CompareOrdinal(a, b);

            var aMoves = a.StartsWith(MovedTypeMigration.IdPrefix, StringComparison.Ordinal);
            var bMoves = b.StartsWith(MovedTypeMigration.IdPrefix, StringComparison.Ordinal);
            if (aMoves != bMoves) return aMoves ? -1 : 1;

            var i = 0;
            var j = 0;
            while (i < a.Length && j < b.Length) {
                if (IsDigit(a[i]) && IsDigit(b[j])) {
                    var number = CompareNumbers(ReadNumber(a, ref i), ReadNumber(b, ref j));
                    if (number != 0) return number;
                } else {
                    if (a[i] != b[j]) return a[i].CompareTo(b[j]);
                    i++;
                    j++;
                }
            }

            var rest = (a.Length - i).CompareTo(b.Length - j);
            return rest != 0 ? rest : string.CompareOrdinal(a, b);
        }

        private static bool IsDigit(char c) {
            return c >= '0' && c <= '9';
        }

        // The digits from the index on, without leading zeros, however many there are.
        private static string ReadNumber(string text, ref int index) {
            var start = index;
            while (index < text.Length && IsDigit(text[index])) index++;
            return text.Substring(start, index - start).TrimStart('0');
        }

        private static int CompareNumbers(string a, string b) {
            return a.Length != b.Length ? a.Length.CompareTo(b.Length) : string.CompareOrdinal(a, b);
        }
    }
}
