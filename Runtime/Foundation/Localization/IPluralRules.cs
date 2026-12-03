namespace BBUnity.Localization {
    /// <summary>Chooses the plural category of a number for one language. A locale definition names its rule set.</summary>
    public interface IPluralRules {
        PluralCategory Select(double number);
    }

    /// <summary>English: exactly 1 is One, everything else (including 0, 1.5 and negatives) is Other.</summary>
    public sealed class EnglishPluralRules : IPluralRules {

        public static readonly EnglishPluralRules Instance = new EnglishPluralRules();

        public PluralCategory Select(double number) {
            return number == 1d ? PluralCategory.One : PluralCategory.Other;
        }
    }
}
