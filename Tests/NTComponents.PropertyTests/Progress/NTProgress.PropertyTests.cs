using System.Globalization;

namespace NTComponents.PropertyTests.Progress;

public class NTProgress_PropertyTests {
    private static readonly Gen<double> _number = Gen.OneOf(Gen.Double[-10, 200], Gen.OneOf(0d, 1e300, -1e300, double.Epsilon, double.PositiveInfinity, double.NegativeInfinity, double.NaN));

    [Fact]
    public void AnyValue_IsReportedInsideTheRange() => Gen.Select(_number, _number).Sample((value, max) => {
        // Arrange
        using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;

        // Act
        var cut = context.Render<NTProgress>(parameters => parameters.Add(progress => progress.Value, value).Add(progress => progress.Max, max).Add(progress => progress.AriaLabel, "Loading"));

        // Assert
        var bar = cut.Find("[role=progressbar]");
        var shown = double.Parse(bar.GetAttribute("aria-valuenow")!, CultureInfo.InvariantCulture);
        shown.Should().BeInRange(0, double.Parse(bar.GetAttribute("aria-valuemax")!, CultureInfo.InvariantCulture));
        cut.Markup.Should().NotContain("NaN").And.NotContain("Infinity");
    });
}
