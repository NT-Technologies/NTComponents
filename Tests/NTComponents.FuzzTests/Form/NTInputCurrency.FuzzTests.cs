using NTComponents.FuzzTests.Support;
using System.Text;

namespace NTComponents.FuzzTests.Form;

/// <summary>Typed or posted currency text parses to an amount with no more decimals than the currency shows, or is rejected. Any exception is a finding.</summary>
internal static class NTInputCurrency_FuzzTests {
    // Separators before and after each other, a trailing symbol, a symbol with a '.', and the Arabic decimal separator
    private static readonly CurrencyParser[] _parsers = [.. new[] { ("en-US", "USD"), ("de-DE", "EUR"), ("de-CH", "CHF"), ("en-US", "DKK"), ("ar-SA", "SAR") }
        .Select(format => RenderedInput.Create<CurrencyParser, decimal?>(new() { ["CultureCode"] = format.Item1, ["CurrencyCode"] = format.Item2 }))];

    public static void Parse(ReadOnlySpan<byte> data) {
        var text = Encoding.UTF8.GetString(data);

        foreach (var parser in _parsers) {
            if (parser.Parse(text) is { } amount && decimal.Round(amount, 2) != amount) {
                throw new InvalidOperationException($"{parser.CultureCode} {parser.CurrencyCode} accepted {amount}, which has more than 2 decimals.");
            }
        }
    }

    private sealed class CurrencyParser : NTInputCurrency {
        public decimal? Parse(string text) => TryParseValueFromString(text, out var result, out _) ? result : null;
    }
}
