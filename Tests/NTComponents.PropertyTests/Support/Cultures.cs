using System.Globalization;

namespace NTComponents.PropertyTests.Support;

internal static class Cultures {
    /// <summary>Cultures that differ in decimal and group separators, negative signs, calendars, digits, and currency decimals.</summary>
    public static readonly Gen<string> Any = Gen.OneOf("en-US", "de-DE", "fr-FR", "de-CH", "sv-SE", "da-DK", "ja-JP", "pt-BR", "hi-IN", "ar-SA", "fa-IR", "th-TH", "vi-VN");

    /// <summary>Runs <paramref name="action" /> under <paramref name="culture" />, then restores the thread's own.</summary>
    public static void Run(string culture, Action action) {
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try {
            action();
        }
        finally {
            CultureInfo.CurrentCulture = original;
        }
    }
}
