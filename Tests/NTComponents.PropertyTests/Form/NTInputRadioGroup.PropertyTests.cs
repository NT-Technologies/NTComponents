using NTComponents.PropertyTests.Support;

namespace NTComponents.PropertyTests.Form;

public class NTInputRadioGroup_PropertyTests {
    private static readonly Gen<DateTime> _minute = Gen.Int[0, 3_000_000].Select(minutes => new DateTime(2020, 1, 1).AddMinutes(minutes));

    [Fact]
    public void ChoosingAnyRadioInAnyCulture_StoresItsValue() {
        Gen.Select(Gen.Decimal[-1000m, 1000m], Gen.Int[-100_000, 100_000].Select(hundredths => hundredths / 100d), Gen.Int, Gen.Enum<DayOfWeek>(), _minute, Cultures.Any).Sample((decimalValue, doubleValue, intValue, enumValue, minute, culture) => Cultures.Run(culture, () => {
            StoresItsValue(decimalValue);
            StoresItsValue(doubleValue);
            StoresItsValue(intValue);
            StoresItsValue(enumValue);
            StoresItsValue(minute);
            StoresItsValue(DateOnly.FromDateTime(minute));
            StoresItsValue(TimeOnly.FromDateTime(minute));
        }));
    }

    [Fact]
    public void ChoosingAnyDouble_StoresItsValue() => Gen.OneOf(Gen.Double[-1e-5, 1e-5], Gen.Double[1e16, 1e20]).Sample(StoresItsValue);

    [Fact]
    public void ChoosingAnyTimeToTheSecond_StoresItsValue() => Gen.Int[0, 86_399].Sample(second => StoresItsValue(TimeOnly.FromTimeSpan(TimeSpan.FromSeconds(second))));

    private static void StoresItsValue<TValue>(TValue value) where TValue : struct {
        // Arrange
        using var field = new BoundField<NTInputRadioGroup<TValue?>, TValue?>(null, parameters => parameters.AddChildContent<NTInputRadio<TValue?>>(radio => radio.Add(r => r.Value, value).Add(r => r.Label, "Option")));

        // Act
        var radio = field.Cut.Find("input[type=radio]");
        radio.Change(radio.GetAttribute("value"));

        // Assert
        field.Value.Should().Be(value);
        field.Cut.Find("input[type=radio]").HasAttribute("checked").Should().BeTrue();
    }
}
