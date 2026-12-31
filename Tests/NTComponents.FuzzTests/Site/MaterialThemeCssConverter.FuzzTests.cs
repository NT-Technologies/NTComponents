using NTComponents.Site.Tools;
using System.Text;

namespace NTComponents.FuzzTests.Site;

// The documentation site's theme converter parses uploaded CSS files.
internal static class MaterialThemeCssConverter_FuzzTests {
    private const string Body = "{ --md-sys-color-primary: #000000; }";

    // light.css is converted first, so it takes the fuzzed content; the other five stay valid.
    private static readonly MaterialThemeSourceFile[] _others = [
        new("light-mc.css", ".light-medium-contrast " + Body),
        new("light-hc.css", ".light-high-contrast " + Body),
        new("dark.css", ".dark " + Body),
        new("dark-mc.css", ".dark-medium-contrast " + Body),
        new("dark-hc.css", ".dark-high-contrast " + Body)
    ];

    public static void Convert(ReadOnlySpan<byte> data) {
        var light = new MaterialThemeSourceFile("light.css", Encoding.UTF8.GetString(data));
        try {
            MaterialThemeCssConverter.ConvertFiles([light, .. _others]);
        }
        catch (MaterialThemeConversionException) {
            // The documented way to reject a file.
        }
    }
}
