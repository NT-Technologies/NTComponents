using NTComponents.PropertyTests.Support;
using System.Globalization;
using System.Text.RegularExpressions;

namespace NTComponents.PropertyTests.Form;

public partial class NTInputSlider_PropertyTests {
    private static readonly Gen<int> _number = Gen.OneOf(Gen.Int[-20, 20], Gen.Int[-1000, 1000]);

    // Numbers in and out of range, numbers only a double can hold, and text that is no number
    private static readonly Gen<string> _typed = Gen.Frequency((8, _number.Select(number => number.ToString(CultureInfo.InvariantCulture))), (2, Gen.OneOf("Infinity", "-Infinity", "NaN", "1e300", "", "abc", "1.5.5")));

    [Fact]
    public void AnyInput_KeepsTheValueInsideTheBounds() => Gen.Select(_number, _number, _number, _typed).Sample((min, max, initial, typed) => {
        // Arrange: a maximum below the minimum leaves the minimum as the only value
        var highest = Math.Max(min, max);
        using var field = new BoundField<NTInputSlider<double>, double>(Math.Clamp(initial, min, highest), parameters => parameters.Add(slider => slider.Min, min).Add(slider => slider.Max, max));

        // Act
        field.Cut.Find("input[type=range]").Input(typed);

        // Assert
        field.Value.Should().BeInRange(min, highest);
    });

    [Fact]
    public void AnyInteger_StoresTheNearestValueInTheBounds() {
        Gen.Select(_number, _number, _number, _number).Sample((min, max, initial, typed) => {
            // Arrange
            using var field = new BoundField<NTInputSlider<int>, int>(initial, parameters => parameters.Add(slider => slider.Min, min).Add(slider => slider.Max, max));

            // Act
            field.Cut.Find("input[type=range]").Input(typed.ToString(CultureInfo.InvariantCulture));

            // Assert
            field.Value.Should().Be(Math.Clamp(typed, min, Math.Max(min, max)));
        });
    }

    [Fact]
    public void AnyBoundValue_RendersInsideTheBoundsAndTrack() {
        Gen.Select(_number, _number, _number, Gen.Enum<NTSliderVariant>()).Sample((min, max, value, variant) => {
            // Arrange
            var shown = Math.Clamp(value, min, Math.Max(min, max));
            var percent = max > min ? (shown - min) * 100d / (max - min) : 0;

            // Act
            using var field = new BoundField<NTInputSlider<int>, int>(value, parameters => parameters.Add(slider => slider.Min, min).Add(slider => slider.Max, max).Add(slider => slider.Variant, variant).Add(slider => slider.ShowValueIndicator, true));

            // Assert: a centered track runs between the middle and the handle
            field.Cut.Find("input[type=range]").GetAttribute("value").Should().Be(shown.ToString(CultureInfo.InvariantCulture));
            field.Cut.Find("output").TextContent.Should().Be(shown.ToString(CultureInfo.InvariantCulture));
            var (start, end) = TrackPercents(field.Cut.Markup);
            start.Should().BeApproximately(variant == NTSliderVariant.Centered ? Math.Min(50, percent) : 0, 0.001);
            end.Should().BeApproximately(variant == NTSliderVariant.Centered ? Math.Max(50, percent) : percent, 0.001);
        });
    }

    [Fact]
    public void RangeSlider_AnySequenceOfEdits_KeepsTheHandlesOrderedAndInBounds() {
        Gen.Select(_number, _number, _number, _number, Gen.Select(Gen.Bool, _number).Array[1, 5]).Sample((min, max, start, end, edits) => {
            // Arrange: the model of both handles, which first normalizes the bound range
            int Clamp(int value) => Math.Clamp(value, min, Math.Max(min, max));
            var low = Math.Min(Clamp(start), Clamp(end));
            var high = Math.Max(Clamp(start), Clamp(end));
            using var field = new BoundField<NTInputRangeSlider<int>, NTSliderRange<int>>(new(start, end), parameters => parameters.Add(slider => slider.Min, min).Add(slider => slider.Max, max).Add(slider => slider.ShowValueIndicator, true));
            AssertShows(field.Cut, low, high);
            var (startPercent, endPercent) = TrackPercents(field.Cut.Markup);
            startPercent.Should().BeApproximately(max > min ? (low - min) * 100d / (max - min) : 0, 0.001);
            endPercent.Should().BeApproximately(max > min ? (high - min) * 100d / (max - min) : 0, 0.001);

            foreach (var (editsStart, typed) in edits) {
                // Act
                field.Cut.FindAll("input[type=range]")[editsStart ? 0 : 1].Input(typed.ToString(CultureInfo.InvariantCulture));

                // Assert: a handle moves to the nearest value it can take, and never past the other handle
                (low, high) = editsStart ? (Math.Min(Clamp(typed), high), high) : (low, Math.Max(Clamp(typed), low));
                (field.Value.Start, field.Value.End).Should().Be((low, high));
                AssertShows(field.Cut, low, high);
            }
        });
    }

    private static void AssertShows(IRenderedComponent<NTInputRangeSlider<int>> cut, int low, int high) {
        string[] expected = [low.ToString(CultureInfo.InvariantCulture), high.ToString(CultureInfo.InvariantCulture)];
        cut.FindAll("input[type=range]").Select(input => input.GetAttribute("value")).Should().Equal(expected);
        cut.FindAll("output").Select(output => output.TextContent).Should().Equal(expected);
    }

    private static (double Start, double End) TrackPercents(string markup) => (Percent(StartPercent().Match(markup)), Percent(EndPercent().Match(markup)));

    private static double Percent(Match match) => double.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture);

    [GeneratedRegex("--nt-slider-start-percent:([0-9.]+)%")]
    private static partial Regex StartPercent();

    [GeneratedRegex("--nt-slider-end-percent:([0-9.]+)%")]
    private static partial Regex EndPercent();
}
