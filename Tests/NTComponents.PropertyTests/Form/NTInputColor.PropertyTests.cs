using NTComponents.PropertyTests.Support;

namespace NTComponents.PropertyTests.Form;

public class NTInputColor_PropertyTests {
    private static readonly Gen<string> _hex = Gen.OneOf(3, 6, 8).SelectMany(length => Gen.String[Gen.Char["0123456789abcdefABCDEFfF"], length, length]);

    [Fact]
    public void HexColor_StoresItsCanonicalForm() {
        Gen.Select(_hex, Gen.Bool, Gen.Bool, Gen.OneOf("", " ", "\t ")).Sample((hex, showAlpha, hash, padding) => {
            // Arrange
            using var field = Render(showAlpha);
            var digits = hex.ToLowerInvariant();
            var expected = digits.Length == 3 ? $"#{digits[0]}{digits[0]}{digits[1]}{digits[1]}{digits[2]}{digits[2]}"
                : digits.Length == 8 && showAlpha && !digits.EndsWith("ff", StringComparison.Ordinal) ? $"#{digits}"
                : $"#{digits[..6]}";

            // Act
            field.Cut.Find("input.nt-input-control").Change($"{padding}{(hash ? "#" : "")}{hex}{padding}");

            // Assert
            field.Value.Should().Be(expected);
        });
    }

    [Fact]
    public void TextThatIsNotAHexColor_KeepsTheStoredValue() {
        // One character that is no hex digit anywhere in text of an accepted length, or only hex digits in a length that is not accepted
        var invalid = Gen.OneOf(
            Gen.Select(_hex, Gen.Int[0, 7], Gen.Char["gGzZ-#.é٣"], (hex, at, bad) => string.Concat(hex.AsSpan(0, at % hex.Length), [bad], hex.AsSpan(at % hex.Length + 1))).Select(text => $"#{text}"),
            Gen.OneOf(1, 2, 4, 5, 7, 9, 12).SelectMany(length => Gen.String[Gen.Char["0123456789abcdef"], length, length]));

        Gen.Select(invalid, Gen.Bool).Sample((typed, showAlpha) => {
            // Arrange
            using var field = Render(showAlpha);

            // Act
            field.Cut.Find("input.nt-input-control").Change(typed);

            // Assert
            field.Value.Should().Be("#123456");
        });
    }

    private static BoundField<NTInputColor, string?> Render(bool showAlpha) => new("#123456", parameters => parameters.Add(component => component.ShowAlpha, showAlpha));
}
