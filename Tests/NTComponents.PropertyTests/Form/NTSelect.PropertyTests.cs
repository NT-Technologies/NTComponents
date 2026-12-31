using NTComponents.PropertyTests.Support;
using System.Globalization;

namespace NTComponents.PropertyTests.Form;

public class NTSelect_PropertyTests {
    [Fact]
    public void EnumName_SelectsItsValueInAnyCase() {
        Gen.Select(Gen.Enum<DayOfWeek>(), Gen.Bool).Sample((day, upper) => {
            // Arrange
            using var field = new BoundField<NTSelect<DayOfWeek>, DayOfWeek>(DayOfWeek.Friday);

            // Act
            field.Cut.Find("select").Change(upper ? day.ToString().ToUpperInvariant() : day.ToString().ToLowerInvariant());

            // Assert
            field.Value.Should().Be(day);
        });
    }

    [Fact]
    public void NumberOutsideTheEnum_KeepsTheStoredValue() {
        Gen.OneOf(Gen.Int[int.MinValue, -1], Gen.Int[7, int.MaxValue]).Sample(number => {
            // Arrange
            using var field = new BoundField<NTSelect<DayOfWeek>, DayOfWeek>(DayOfWeek.Friday);

            // Act
            field.Cut.Find("select").Change(number.ToString(CultureInfo.InvariantCulture));

            // Assert
            field.Value.Should().Be(DayOfWeek.Friday);
        });
    }

    // An app writes an option as text, such as value="1.5", or as value="@amount", which Blazor writes in the current culture.
    [Fact]
    public void NumberOptionWrittenEitherWayInAnyCulture_StoresItsValueAndStaysChosen() {
        Gen.Select(Gen.Decimal[-10_000_000m, 10_000_000m], Gen.Int[-100_000_000, 100_000_000].Select(hundredths => hundredths / 100d), Gen.Int, Gen.Bool, Cultures.Any).Sample((amount, ratio, count, inCulture, culture) => Cultures.Run(culture, () => {
            var format = inCulture ? CultureInfo.CurrentCulture : CultureInfo.InvariantCulture;
            StoresTheOption<decimal?>(amount, amount.ToString(format));
            StoresTheOption<double?>(ratio, ratio.ToString(format));
            StoresTheOption<int?>(count, count.ToString(format));
        }));
    }

    // The server reads a form post as invariant text, whatever the user's culture.
    [Fact]
    public void ReadOnlyValueInAnyCulture_PostsInvariantText() {
        Gen.Select(Gen.Decimal[-10_000m, 10_000m], Gen.Int[0, 25_000].Select(new DateOnly(2000, 1, 1).AddDays), Gen.Long[0, TimeSpan.TicksPerDay - 1], Cultures.Any).Sample((amount, day, ticks, culture) => Cultures.Run(culture, () => {
            decimal.Parse(Posted(amount), CultureInfo.InvariantCulture).Should().Be(amount);
            DateOnly.Parse(Posted(day), CultureInfo.InvariantCulture).Should().Be(day);
            TimeOnly.Parse(Posted(new TimeOnly(ticks)), CultureInfo.InvariantCulture).Should().Be(new TimeOnly(ticks));
        }));
    }

    private static void StoresTheOption<TValue>(TValue value, string option) {
        // Arrange
        using var field = new BoundField<NTSelect<TValue>, TValue>(default!);

        // Act
        field.Cut.Find("select").Change(option);

        // Assert
        field.Value.Should().Be(value);
        field.Cut.Find("select").GetAttribute("value").Should().Be(option);
    }

    private static string Posted<TValue>(TValue value) {
        using var field = new BoundField<NTSelect<TValue>, TValue>(value, parameters => parameters.Add(select => select.ReadOnly, true));
        return field.Cut.Find("input[type=hidden]").GetAttribute("value")!;
    }
}
