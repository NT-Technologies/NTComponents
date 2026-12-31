using NTComponents.Site.Tools;

namespace NTComponents.PropertyTests.Site;

public class MaterialThemeCssConverter_PropertyTests {
    private static readonly (string FileName, string Selector)[] _themes = [("light.css", ".light"), ("light-mc.css", ".light-medium-contrast"), ("light-hc.css", ".light-high-contrast"), ("dark.css", ".dark"), ("dark-mc.css", ".dark-medium-contrast"), ("dark-hc.css", ".dark-high-contrast")];

    private static readonly Gen<string> _space = Gen.OneOf("", " ", "  ", "\t", "\n", "\r\n", " \r\n\t ");

    private static readonly Gen<string> _value = Gen.OneOf("#000000", "#FFfa01", "rgb(1 2 3 / 50%)", "rgb(4, 5, 6)", "var(--other, #fff)", "oklch(0.7 0.1 200)", "light-dark(#fff, #000)");

    // Declarations and text the converter must ignore.
    private static readonly Gen<string> _unrelated = Gen.OneOf("", "color: red;", "--brand-token: 1px;", "--md-ref-palette-primary40: #111111;", "/* source: theme builder */", "font-family: \"Roboto\", sans-serif;");

    // Words that also occur in the token suffixes, so renaming is tried where a name looks like a suffix. Beside a color "a",
    // the tokens of a color "a-on-on" can be read in two ways, so no name ends like that.
    private static readonly Gen<string> _extendedName = Gen.OneOf("brand", "add", "on", "color", "container", "sale2", "Accent", "a_b").Array[1, 3].Select(words => string.Join('-', words)).Where(name => !name.EndsWith("-on-on", StringComparison.Ordinal));

    // System tokens, and the four tokens the Theme Builder writes for each extended color, in any order.
    private static readonly Gen<(string Source, string Converted)[]> _tokens = Gen.Select(_extendedName.Array[0, 3], _extendedName.Array[0, 3], Gen.Int.Array[15]).Select((systemNames, colors, order) => {
        var tokens = new List<(string Source, string Converted)>();
        foreach (var token in systemNames.Select(name => Rename(0, name)).Distinct()) {
            tokens.Add(token);
        }

        foreach (var color in colors) {
            // Colors that share a token name, such as "add" and "add-on", are rejected by design, so only the first is kept.
            var added = Enumerable.Range(1, 4).Select(kind => Rename(kind, color)).ToArray();
            if (!added.Any(token => tokens.Exists(other => other.Source == token.Source || other.Converted == token.Converted))) {
                tokens.AddRange(added);
            }
        }

        return tokens.Where(token => token.Converted != "--nt-color-primary").Zip(order).OrderBy(pair => pair.Second).Select(pair => pair.First).ToArray();
    });

    private static readonly Gen<ThemeFile> _file = Gen.Select(_tokens, Gen.Select(_value, _space.Array[4], _unrelated).Array[15], _space.Array[4], _unrelated, Gen.Bool, _value).Select((tokens, declarations, outer, unrelated, semicolon, primary) => {
        var body = $"--md-sys-color-primary:{outer[0]}{primary}";
        foreach (var ((source, _), (value, spaces, noise)) in tokens.Zip(declarations)) {
            body += $"{spaces[0]};{noise}{spaces[1]}{source}{spaces[2]}:{spaces[3]}{value}";
        }

        KeyValuePair<string, string>[] expected = [new("--nt-color-primary", primary), .. tokens.Zip(declarations).Select(pair => new KeyValuePair<string, string>(pair.First.Converted, pair.Second.Item1))];
        return new ThemeFile($"{outer[1]}{body}{(semicolon ? ";" : "")}{outer[2]}", unrelated, outer[3], expected);
    });

    [Fact]
    public void AnyTheme_GivesExactlyTheRenamedTokensInOrder() => _file.Array[6].Sample(AssertConverts);

    private static (string Source, string Converted) Rename(int kind, string name) => kind switch {
        0 => ($"--md-sys-color-{name}", $"--nt-color-{name}"),
        1 => ($"--md-extended-color-{name}-color", $"--nt-color-{name}"),
        2 => ($"--md-extended-color-{name}-on-color", $"--nt-color-on-{name}"),
        3 => ($"--md-extended-color-{name}-color-container", $"--nt-color-{name}-container"),
        _ => ($"--md-extended-color-{name}-on-color-container", $"--nt-color-on-{name}-container")
    };

    private static void AssertConverts(ThemeFile[] files) {
        // Arrange
        var sources = _themes.Select((theme, i) => {
            var before = files[i].Unrelated.StartsWith("/*", StringComparison.Ordinal) || files[i].Unrelated.Length == 0 ? "" : $"body {{ {files[i].Unrelated} }}";
            return new MaterialThemeSourceFile(theme.FileName, $"{before}{files[i].Space}{theme.Selector}{files[i].Space}{{{files[i].Body}}}{files[i].Space}");
        }).ToArray();

        // Act
        var converted = MaterialThemeCssConverter.ConvertFiles(sources);

        // Assert
        for (var i = 0; i < _themes.Length; i++) {
            converted[i].Name.Should().Be(_themes[i].FileName);
            converted[i].Properties.Should().Equal(files[i].Expected.ToDictionary());
            converted[i].TokenCount.Should().Be(files[i].Expected.Length);

            // The downloaded text: ":root {", color-scheme, one line per token, "}".
            var lines = converted[i].Content.Split("\r\n");
            lines[2..^2].Should().Equal(files[i].Expected.Select(property => $"    {property.Key}: {property.Value};"));
        }
    }

    private sealed record ThemeFile(string Body, string Unrelated, string Space, KeyValuePair<string, string>[] Expected);
}
