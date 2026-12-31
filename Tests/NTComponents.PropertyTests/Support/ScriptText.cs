using System.Text.Json;
using System.Text.RegularExpressions;

namespace NTComponents.PropertyTests.Support;

/// <summary>Text written into an inline script, and how a browser reads it back.</summary>
internal static class ScriptText {
    /// <summary>Text with what ends a script, a string literal, or a line in one.</summary>
    public static readonly Gen<string> Any = Gen.OneOf(Gen.OneOf("</script>", "<!--", "\"", "'", "\\", "\n", "\u2028", "{0}", "é", "😀", "a"), Gen.String[Gen.Char[' ', '~'], 0, 5]).Array[0, 4].Select(string.Concat);

    /// <summary>The string a script's object literal gives <paramref name="name" />.</summary>
    public static string? Property(string script, string name) => JsonSerializer.Deserialize<string>(Regex.Match(script, $"^\\s*\"?{name}\"?: (\"(?:[^\"\\\\]|\\\\.)*\")", RegexOptions.Multiline).Groups[1].Value);
}
