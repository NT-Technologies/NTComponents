using NTComponents.PropertyTests.Support;
using System.Globalization;
using System.Numerics;

namespace NTComponents.PropertyTests.Form;

public class NTInputNumeric_PropertyTests {
    private static readonly Gen<decimal> _decimal = Gen.OneOf(Gen.Decimal[-1000m, 1000m], Gen.Decimal);

    private static readonly Gen<double> _double = Gen.OneOf(Gen.Double[-1000, 1000], Gen.Double[-1e15, 1e15]);

    private static readonly Gen<BigInteger> _bigInteger = Gen.Select(Gen.Long, Gen.Long, (high, low) => (BigInteger)high * long.MaxValue + low);

    [Fact]
    public void Number_RendersAndReadsBackUnchanged() {
        Gen.Select(_decimal, _double, Gen.Int, _bigInteger).Sample((decimalValue, doubleValue, intValue, bigIntegerValue) => Cultures.Run("en-US", () => {
            ReadsBack(decimalValue);
            ReadsBack(doubleValue);
            ReadsBack(intValue);
            ReadsBack(bigIntegerValue);
        }));
    }

    [Fact]
    public void NumberInAnyCulture_RendersAndReadsBackUnchanged() => Gen.Select(_decimal, Cultures.Any).Sample((value, culture) => Cultures.Run(culture, () => ReadsBack(value)));

    private static void ReadsBack<TNumber>(TNumber value) where TNumber : struct, INumber<TNumber> {
        // Arrange
        using var bound = new BoundField<NTInputNumeric<TNumber>, TNumber?>(value);
        using var empty = new BoundField<NTInputNumeric<TNumber>, TNumber?>(null);

        // Act
        var rendered = bound.Cut.Find("input").GetAttribute("value");
        empty.Cut.Find("input").Change(rendered);

        // Assert: a number input holds invariant text, whatever the user's culture
        rendered.Should().Be(value.ToString(null, CultureInfo.InvariantCulture));
        empty.Value.Should().Be(value);
    }
}
