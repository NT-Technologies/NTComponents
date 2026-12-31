using NTComponents.PropertyTests.Support;

namespace NTComponents.PropertyTests.Form;

public class NTCombobox_PropertyTests {
    // Text with the characters HTML and JSON escape, and text that differs only in case or spaces
    private static readonly Gen<string> _text = Gen.OneOf(Gen.OneOf("", " ", "a", "A", "\"", "<b>", "é", "a,b"), Gen.String[Gen.Char.AlphaNumeric, 1, 5]);

    [Fact]
    public void ChoosingAnyOptions_StoresTheirValuesInOrder() {
        Gen.Select(_text.HashSet[1, 6], Gen.Int.HashSet[1, 6], Gen.Decimal[-10m, 10m].HashSet[1, 6], Gen.Int[0, 63]).Sample((texts, numbers, amounts, chosen) => {
            StoresTheirValues([.. texts], chosen);
            StoresTheirValues([.. numbers], chosen);
            StoresTheirValues([.. amounts], chosen);
        });
    }

    [Fact]
    public void ChoosingAnyTimes_StoresTheirValuesInOrder() => Gen.Select(Gen.Int[0, 300].HashSet[1, 6], Gen.Int[0, 63]).Sample((seconds, chosen) => StoresTheirValues([.. seconds.Select(second => new TimeOnly(9, 0).Add(TimeSpan.FromSeconds(second)))], chosen));

    // The bits of chosen pick the options.
    private static void StoresTheirValues<TValue>(TValue[] values, int chosen) {
        // Arrange
        using var field = new BoundField<NTCombobox<TValue>, IReadOnlyList<TValue>>([], parameters => parameters.Add(combobox => combobox.Items, [.. values.Select((value, index) => new NTComboboxOption<TValue>(value, $"Option {index}"))]));
        var options = field.Cut.FindAll("[data-nt-combobox-option]").Where((_, index) => (chosen >> index & 1) == 1).Select(option => option.GetAttribute("data-nt-combobox-value")!).ToArray();

        // Act: the browser script reports the values of the chosen options
        field.Cut.InvokeAsync(() => field.Cut.Instance.NotifyComboboxSelectionChanged(options)).GetAwaiter().GetResult();

        // Assert
        field.Value.Should().Equal(values.Where((_, index) => (chosen >> index & 1) == 1));
    }
}
