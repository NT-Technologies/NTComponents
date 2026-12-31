using NTComponents.PropertyTests.Support;

namespace NTComponents.PropertyTests.Form;

public class NTInputText_PropertyTests {
    // Digit slots and the literals phone masks use, with at least one slot.
    private static readonly Gen<string> _mask = Gen.Select(Gen.String[Gen.Char["#####()- +."], 0, 14], Gen.String[Gen.Char["#####()- +."], 0, 6], (start, end) => $"{start}#{end}").Where(mask => mask.Trim().Length > 0);

    private static readonly Gen<string> _typed = Gen.String[Gen.Char["0123456789()- +.x"], 1, 24];

    [Fact]
    public void PhoneText_ShowsItsDigitsInTheMask() {
        Gen.Select(_mask, _typed).Sample((mask, typed) => {
            // Arrange
            using var field = Render(typed, mask);
            var slots = mask.Count(character => character == '#');
            var digits = string.Concat(typed.Where(char.IsAsciiDigit).Take(slots));

            // Act
            var shown = field.Cut.Find("input[type=tel]").GetAttribute("value")!;

            // Assert: digits fill the slots in order, and everything else shown is the mask's own text
            string.Concat(shown.Where(char.IsAsciiDigit)).Should().Be(digits);
            shown.Select((character, index) => mask[index] == '#' ? char.IsAsciiDigit(character) : character == mask[index]).Should().NotContain(false);
        });
    }

    [Fact]
    public void ShownPhoneText_StoresTheSameValueWhenTypedAgain() {
        Gen.Select(_mask, _typed).Sample((mask, typed) => {
            // Arrange
            using var first = Render(null, mask);
            first.Cut.Find("input[type=tel]").Change(typed);
            using var stored = Render(first.Value, mask);
            using var second = Render(null, mask);

            // Act
            second.Cut.Find("input[type=tel]").Change(stored.Cut.Find("input[type=tel]").GetAttribute("value"));

            // Assert
            string.IsNullOrEmpty(second.Value).Should().Be(string.IsNullOrEmpty(first.Value));
            (second.Value ?? "").Should().Be(first.Value ?? "");
        });
    }

    [Fact]
    public void ShownPhoneTextWithoutOneMaskCharacter_KeepsTheNumber() {
        Gen.Select(Gen.String[Gen.Char["0259"], 7, 7], Gen.Int[0, 7]).Sample((number, position) => {
            // Arrange
            const string mask = "(###) 555-####";
            using var field = Render(null, mask);
            var shown = $"({number[..3]}) 555-{number[3..]}";
            var deleted = Enumerable.Range(0, mask.Length).Where(index => mask[index] != '#').ElementAt(position % 7);

            // Act
            field.Cut.Find("input[type=tel]").Change(shown.Remove(deleted, 1));

            // Assert
            field.Cut.Find("input[type=tel]").GetAttribute("value").Should().Be(shown);
        });
    }

    [Fact]
    public void MaskWithAFixedDigit_KeepsTheStoredNumber() {
        Gen.String[Gen.Char['0', '9'], 10, 10].Sample(number => {
            // Arrange
            using var field = Render(number, "+1 (###) ###-####");

            // Act
            field.Cut.Find("input[type=tel]").Change(field.Cut.Find("input[type=tel]").GetAttribute("value"));

            // Assert
            field.Value.Should().Be(number);
        });
    }

    private static BoundField<NTInputText, string?> Render(string? value, string mask) => new(value, parameters => parameters
        .Add(component => component.InputType, TextInputType.Tel)
        .Add(component => component.PhoneMask, mask));
}
