using NTComponents.PropertyTests.Support;
using System.Globalization;

namespace NTComponents.PropertyTests.Form;

public class NTInputCurrency_PropertyTests {
    private static readonly Gen<string> _currency = Gen.OneOf("USD", "EUR", "GBP", "CHF", "JPY", "PLN", "BRL", "INR", "XYZ");

    // The amount in the smallest unit the culture shows
    private static readonly Gen<long> _amount = Gen.OneOf(Gen.Long[-1000, 1000], Gen.Long[-100_000_000_000, 100_000_000_000]);

    [Fact]
    public void DisplayedAmount_ReadsBackAsTheSameAmount() => Gen.Select(Cultures.Any, _currency, _amount).Sample(ReadsBack);

    [Fact]
    public void SymbolWithADecimalSeparator_ReadsBackAsTheSameAmount() => _amount.Sample(amount => ReadsBack("en-US", "DKK", amount));

    // Cultures put the sign and the symbol in many places, so this takes one of each arrangement rather than random ones.
    // A culture that writes "," for both separators, as mn-Mong-MN does, has no text that can be read back.
    [Fact]
    public void NegativeAmount_ReadsBackInEveryCulture() {
        var cultures = CultureInfo.GetCultures(CultureTypes.SpecificCultures).Where(culture => culture.NumberFormat.CurrencyDecimalSeparator != culture.NumberFormat.CurrencyGroupSeparator).DistinctBy(culture => (culture.NumberFormat.CurrencyNegativePattern, culture.NumberFormat.NegativeSign, culture.NumberFormat.CurrencyDecimalSeparator, culture.NumberFormat.CurrencyGroupSeparator, culture.NumberFormat.CurrencyDecimalDigits, culture.NumberFormat.CurrencySymbol.Contains('.')));

        foreach (var culture in cultures) {
            ReadsBack(culture.Name, new RegionInfo(culture.Name).ISOCurrencySymbol, -123_456_789);
        }
    }

    [Fact]
    public void TypedDecimals_AreCutToTheDigitsTheCurrencyShows() {
        Gen.Select(Gen.Int[0, 1_000_000], Gen.String[Gen.Char['0', '9'], 0, 6], Gen.Bool).Sample((whole, decimals, withSymbol) => {
            // Arrange
            using var field = Render(null, "en-US", "USD", bindOnInput: true);
            var kept = $"{whole}.{decimals[..Math.Min(2, decimals.Length)]}";

            // Act
            field.Cut.Find("input").Input($"{(withSymbol ? "$" : "")}{whole}.{decimals}");

            // Assert: the text being edited gains only the symbol, and the form posts the invariant value
            field.Cut.Find("input").GetAttribute("value").Should().Be($"${kept}");
            field.Value.Should().Be(decimal.Parse(kept, CultureInfo.InvariantCulture));
            field.Cut.Find("nt-form-value[name], input[type=hidden][name]").GetAttribute("value").Should().Be(field.Value!.Value.ToString(CultureInfo.InvariantCulture));
        });
    }

    private static void ReadsBack(string culture, string currency, long amount) {
        // Arrange
        var value = amount / (decimal)Math.Pow(10, CultureInfo.GetCultureInfo(culture).NumberFormat.CurrencyDecimalDigits);
        using var bound = Render(value, culture, currency);
        using var empty = Render(null, culture, currency);

        // Act
        empty.Cut.Find("input").Change(bound.Cut.Find("input").GetAttribute("value"));

        // Assert
        empty.Value.Should().Be(value);
    }

    private static BoundField<NTInputCurrency, decimal?> Render(decimal? value, string culture, string currency, bool bindOnInput = false) => new(value, parameters => parameters
        .Add(component => component.CultureCode, culture)
        .Add(component => component.CurrencyCode, currency)
        .Add(component => component.BindOnInput, bindOnInput));
}
