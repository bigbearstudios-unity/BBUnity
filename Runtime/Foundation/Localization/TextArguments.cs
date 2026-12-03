using System;

namespace BBUnity.Localization {
    /// <summary>One named value that fills a placeholder: a number (formatted per locale) or text.</summary>
    public readonly struct TextArgument {

        public TextArgument(string name, double number) {
            Name = name;
            Number = number;
            Text = null;
            IsNumber = true;
        }

        public TextArgument(string name, string text) {
            Name = name;
            Number = 0d;
            Text = text ?? string.Empty;
            IsNumber = false;
        }

        public string Name { get; }
        public double Number { get; }
        public string Text { get; }
        public bool IsNumber { get; }
    }

    /// <summary>
    /// The named values for a message (<c>{amount}</c>, <c>{killer}</c>), held inline so a small set allocates nothing.
    /// It holds up to <see cref="Capacity"/> values; <c>With</c> returns a copy, so build it in one expression:
    /// <c>new TextArguments().With("count", 3).With("item", name)</c>. Numbers are passed as numbers, never as
    /// pre-formatted strings, so each language formats them for itself.
    /// </summary>
    public struct TextArguments {

        public const int Capacity = 6;

        private TextArgument _a, _b, _c, _d, _e, _f;
        private int _count;

        public int Count => _count;

        public TextArguments With(string name, double number) {
            return Add(new TextArgument(name, number));
        }

        public TextArguments With(string name, string text) {
            return Add(new TextArgument(name, text));
        }

        public bool TryGet(string name, out TextArgument argument) {
            for (var i = 0; i < _count; i++) {
                var candidate = At(i);
                if (string.Equals(candidate.Name, name, StringComparison.Ordinal)) {
                    argument = candidate;
                    return true;
                }
            }
            argument = default;
            return false;
        }

        private TextArguments Add(TextArgument argument) {
            if (string.IsNullOrEmpty(argument.Name)) throw new ArgumentException("An argument needs a name.");
            if (_count >= Capacity) throw new InvalidOperationException("A message takes at most " + Capacity + " arguments.");
            var copy = this;
            switch (_count) {
                case 0: copy._a = argument; break;
                case 1: copy._b = argument; break;
                case 2: copy._c = argument; break;
                case 3: copy._d = argument; break;
                case 4: copy._e = argument; break;
                default: copy._f = argument; break;
            }
            copy._count = _count + 1;
            return copy;
        }

        private TextArgument At(int index) {
            switch (index) {
                case 0: return _a;
                case 1: return _b;
                case 2: return _c;
                case 3: return _d;
                case 4: return _e;
                default: return _f;
            }
        }
    }
}
