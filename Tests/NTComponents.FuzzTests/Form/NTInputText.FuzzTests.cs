using NTComponents.FuzzTests.Support;
using System.Text;

namespace NTComponents.FuzzTests.Form;

/// <summary>Typed or posted phone text stores no more digits than the mask has room for, and shows as text no longer than the mask. Any exception is a finding.</summary>
internal static class NTInputText_FuzzTests {
    private static readonly PhoneParser[] _parsers = [.. new[] { "(###) ###-####", "+## #### ######", "+1 (###) ###-####", "#" }
        .Select(mask => RenderedInput.Create<PhoneParser, string?>(new() { ["InputType"] = TextInputType.Tel, ["PhoneMask"] = mask }))];

    public static void ParsePhone(ReadOnlySpan<byte> data) {
        var text = Encoding.UTF8.GetString(data);

        foreach (var parser in _parsers) {
            var (stored, shown) = parser.Parse(text);
            if (stored?.Count(char.IsDigit) > parser.PhoneMask.Count(character => character == '#') || shown?.Length > parser.PhoneMask.Length) {
                throw new InvalidOperationException($"{parser.PhoneMask} stored '{stored}' and shows '{shown}'.");
            }
        }
    }

    private sealed class PhoneParser : NTInputText {
        public (string? Stored, string? Shown) Parse(string text) {
            TryParseValueFromString(text, out var stored, out _);
            return (stored, FormatValueAsString(stored));
        }
    }
}
