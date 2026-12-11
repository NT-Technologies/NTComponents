using NTComponents.Site.Tools;

namespace NTComponents.Tests.Site;

public class MaterialThemeCssConverter_Tests {

    [Fact]
    public void ConvertFiles_SetsEachThemesColorScheme() {
        string[] names = ["light.css", "light-mc.css", "light-hc.css", "dark.css", "dark-mc.css", "dark-hc.css"];
        var sources = names.Select(name => new MaterialThemeSourceFile(name, $".{SelectorName(name)} {{\n  --md-sys-color-primary: rgb(1 2 3);\n}}")).ToArray();

        var files = MaterialThemeCssConverter.ConvertFiles(sources);

        files.Select(file => file.Content.Split("\r\n")[1]).Should().Equal(
            "    color-scheme: light;", "    color-scheme: light;", "    color-scheme: light;",
            "    color-scheme: dark;", "    color-scheme: dark;", "    color-scheme: dark;");
        files[0].Content.Should().Be(":root {\r\n    color-scheme: light;\r\n    --nt-color-primary: rgb(1 2 3);\r\n}\r\n");
        files[0].TokenCount.Should().Be(1, "color-scheme is not a color token");
    }

    private static string SelectorName(string fileName) => fileName[..^4].Replace("-mc", "-medium-contrast").Replace("-hc", "-high-contrast");
}
