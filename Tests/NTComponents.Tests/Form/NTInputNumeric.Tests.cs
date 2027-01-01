using System.Globalization;
using Microsoft.AspNetCore.Components;
using System.Numerics;

namespace NTComponents.Tests.Form;

public class NTInputNumeric_Tests : BunitContext {

    private sealed class TestModel {
        public int? Count { get; set; }
    }

    [Fact]
    public void Renders_Number_Input() {
        var cut = RenderInput();

        cut.Find("input").GetAttribute("type").Should().Be("number");
    }

    // The library script finds the inputs to protect from the mouse wheel by this type and class.
    [Fact]
    public void Renders_The_Type_And_Class_The_Wheel_Script_Looks_For() {
        // Act
        var cut = RenderInput();

        // Assert
        cut.FindAll("input.nt-input-control[type=number]").Should().ContainSingle();
    }

    [Fact]
    public void Change_Updates_Value() {
        var model = new TestModel();
        var cut = RenderInput(model);

        cut.Find("input").Change("42");

        model.Count.Should().Be(42);
    }

    [Fact]
    public void Supported_Numeric_Types_Render() {
        RenderSupported<sbyte>();
        RenderSupported<byte>();
        RenderSupported<short>();
        RenderSupported<ushort>();
        RenderSupported<int>();
        RenderSupported<uint>();
        RenderSupported<long>();
        RenderSupported<ulong>();
        RenderSupported<BigInteger>();
        RenderSupported<float>();
        RenderSupported<double>();
        RenderSupported<decimal>();
    }

    [Fact]
    public void Empty_Input_Updates_Nullable_Value_To_Null() {
        var model = new TestModel { Count = 42 };
        var cut = RenderInput(model);

        cut.Find("input").Change(string.Empty);

        model.Count.Should().BeNull();
    }

    [Fact]
    public void GermanCulture_RendersAnInvariantDecimalPoint() {
        // Arrange
        var original = CultureInfo.CurrentCulture;
        decimal? amount = 1.5m;

        // Act
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try {
            var cut = Render<NTInputNumeric<decimal>>(parameters => parameters.Bind(input => input.Value, amount, value => amount = value));
            var input = cut.Find("input");
            input.GetAttribute("value").Should().Be("1.5");
            input.Change(input.GetAttribute("value"));
        }
        finally {
            CultureInfo.CurrentCulture = original;
        }

        // Assert
        amount.Should().Be(1.5m);
    }

    private IRenderedComponent<NTInputNumeric<int>> RenderInput(TestModel? model = null) {
        model ??= new TestModel();
        return Render<NTInputNumeric<int>>(parameters => parameters
            .Add(p => p.Value, model.Count)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<int?>(this, value => model.Count = value))
            .Add(p => p.ValueExpression, () => model.Count));
    }

    private void RenderSupported<TNumber>() where TNumber : struct, INumber<TNumber> {
        TNumber? value = default(TNumber);
        var cut = Render<NTInputNumeric<TNumber>>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.ValueExpression, () => value));

        cut.Find("input").GetAttribute("type").Should().Be("number");
    }
}
