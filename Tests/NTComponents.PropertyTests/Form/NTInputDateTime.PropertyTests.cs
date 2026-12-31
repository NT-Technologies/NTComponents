using NTComponents.PropertyTests.Support;

namespace NTComponents.PropertyTests.Form;

public class NTInputDateTime_PropertyTests {
    private static readonly Gen<DateTime> _dateTime = Gen.Long[0, DateTime.MaxValue.Ticks / TimeSpan.TicksPerSecond - 1].Select(seconds => new DateTime(seconds * TimeSpan.TicksPerSecond));

    // Formats a custom picker can show, including day-first ones that read as a different date when taken for month-first.
    private static readonly Gen<string> _dateFormat = Gen.OneOf("yyyy-MM-dd", "MM/dd/yyyy", "dd/MM/yyyy", "dd.MM.yyyy", "d MMM yyyy", "yyyyMMdd");

    [Fact]
    public void DateTimeInAnyCulture_RendersAndReadsBackToTheSecond() => Gen.Select(_dateTime, Cultures.Any).Sample((value, culture) => Cultures.Run(culture, () => ReadsBack(value)));

    // The input has no room for an offset, so only the clock time survives.
    [Fact]
    public void DateTimeOffset_RendersAndReadsBackTheSameClockTime() {
        Gen.Select(_dateTime.Where(value => value.Year is > 1 and < 9999), Gen.Int[-14, 14]).Sample((value, offset) => {
            // Arrange
            using var bound = new BoundField<NTInputDateTime<DateTimeOffset>, DateTimeOffset>(new(value, TimeSpan.FromHours(offset)));
            using var other = new BoundField<NTInputDateTime<DateTimeOffset>, DateTimeOffset>(default);

            // Act
            other.Cut.Find("input").Change(bound.Cut.Find("input").GetAttribute("value"));

            // Assert
            other.Value.DateTime.Should().Be(value);
        });
    }

    [Fact]
    public void DateInAnyCulture_RendersAndReadsBackUnchanged() => Gen.Select(_dateTime, Cultures.Any).Sample((value, culture) => Cultures.Run(culture, () => ReadsBack(DateOnly.FromDateTime(value))));

    [Fact]
    public void TimeInAnyCulture_RendersAndReadsBackToTheSecond() => Gen.Select(_dateTime, Cultures.Any).Sample((value, culture) => Cultures.Run(culture, () => ReadsBack(TimeOnly.FromDateTime(value))));

    [Fact]
    public void MonthOnly_ReadsBackAsTheFirstDayOfTheMonth() {
        _dateTime.Sample(value => {
            var date = DateOnly.FromDateTime(value);
            ReadsBack(date, new DateOnly(date.Year, date.Month, 1), parameters => parameters.Add(component => component.MonthOnly, true));
        });
    }

    [Fact]
    public void CustomPickerInAnyFormat_ReadsBackTheDateItShows() {
        Gen.Select(_dateTime, _dateFormat).Sample((value, format) => {
            var date = DateOnly.FromDateTime(value);
            ReadsBack(date, date, parameters => parameters.Add(component => component.EnableCustomPicker, true).Add(component => component.Format, format));
        });
    }

    private static void ReadsBack<T>(T value) where T : struct => ReadsBack(value, value, _ => { });

    private static void ReadsBack<T>(T value, T expected, Action<ComponentParameterCollectionBuilder<NTInputDateTime<T>>> configure) where T : struct {
        // Arrange
        using var bound = new BoundField<NTInputDateTime<T>, T>(value, configure);
        using var other = new BoundField<NTInputDateTime<T>, T>(default, configure);

        // Act
        other.Cut.Find("input").Change(bound.Cut.Find("input").GetAttribute("value"));

        // Assert
        other.Value.Should().Be(expected);
    }
}
