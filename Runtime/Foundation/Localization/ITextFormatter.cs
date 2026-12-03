using System.Globalization;

namespace BBUnity.Localization {
    /// <summary>
    /// A named formatter used as <c>{value:name}</c> in a message. Register extra ones on the
    /// <see cref="MessageFormatter"/> (currency, duration, input glyphs and so on come from the systems that own them).
    /// </summary>
    public interface ITextFormatter {
        string Name { get; }
        string Format(in TextArgument argument, CultureInfo culture);
    }

    /// <summary><c>{value:number}</c>: the number in the locale's style, with up to three decimals.</summary>
    public sealed class NumberTextFormatter : ITextFormatter {
        public string Name => "number";

        public string Format(in TextArgument argument, CultureInfo culture) {
            return argument.IsNumber ? argument.Number.ToString("#,##0.###", culture) : argument.Text;
        }
    }

    /// <summary><c>{value:percent}</c>: a fraction shown as a percentage (0.25 is 25%).</summary>
    public sealed class PercentTextFormatter : ITextFormatter {
        public string Name => "percent";

        public string Format(in TextArgument argument, CultureInfo culture) {
            return argument.IsNumber ? argument.Number.ToString("P0", culture) : argument.Text;
        }
    }
}
