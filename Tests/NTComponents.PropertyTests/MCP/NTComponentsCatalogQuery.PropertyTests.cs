using NTComponents.MCP.Catalog;

namespace NTComponents.PropertyTests.MCP;

public class NTComponentsCatalogQuery_PropertyTests {
    private static readonly NTComponentsCatalog _catalog = new();
    private static readonly string[] _typeNames = ReadTypeNames();

    // No word is a type name. A query that is exactly a type name is ranked as that name, so spelling matters there.
    private static readonly Gen<string[]> _words = Gen.OneOf("grid", "sort", "color", "button", "nav", "input", "date", "nt", "tab", "of", "zzz").Array[1, 4];

    [Fact]
    public void TermOrderCaseSeparatorsAndRepeats_DoNotChangeTheResults() {
        var respelled = _words.SelectMany(words => Gen.Select(Gen.Shuffle(words.Concat(words).ToArray()), Gen.Int[0, words.Length * 2], Gen.OneOf(" ", "  ", "\t", "\r\n", ".", ",", ";", ":", "/", "\\", "-", "_", "(", ")", "[", "]", "{", "}", "<", ">").Array[words.Length * 3], Gen.Bool.Array[64])
            .Select((shuffled, extras, separators, upper) => {
                // Every word at least once, in a new order, with some repeated.
                var terms = shuffled.Distinct().Concat(shuffled.Take(extras)).ToArray();
                var text = string.Concat(terms.Select((term, i) => separators[i] + term));
                return (Words: words, Query: new string([.. text.Select((character, i) => upper[i % upper.Length] ? char.ToUpperInvariant(character) : character)]));
            }));

        Gen.Select(respelled, Gen.OneOf<string?>(null, "Component", "enum", "Helper")).Sample((input, category) => {
            // Arrange
            var expected = _catalog.SearchPage(string.Join(' ', input.Words), 200, category: category);

            // Act
            var actual = _catalog.SearchPage(input.Query, 200, category: category);

            // Assert
            actual.TotalCount.Should().Be(expected.TotalCount);
            actual.Items.Select(item => (item.FullName, item.Score)).Should().Equal(expected.Items.Select(item => (item.FullName, item.Score)));
        });
    }

    [Fact]
    public void SuggestedQuery_FindsTheSuggestedType() {
        var suggestions = 0;
        var typo = Gen.Select(Gen.OneOf(_typeNames), Gen.Int[0, 100], Gen.Int[0, 3], Gen.Char['a', 'z'].Array[1, 3]).Select((name, position, edit, letters) => {
            var at = position % name.Length;
            return edit switch {
                0 => name.Remove(at, 1),
                1 => name.Insert(at, new string(letters)),
                2 => name.Remove(at, 1).Insert(at, new string(letters)),
                _ => name + new string(letters)
            };
        });

        Gen.Select(typo, Gen.OneOf<string?>(null, "Component", "Enum", "Helper")).Sample((query, category) => {
            // Arrange
            var suggestion = _catalog.SearchPage(query, 1, category: category).DidYouMean;
            if (suggestion is null) {
                return;
            }

            Interlocked.Increment(ref suggestions);

            // Act
            var results = _catalog.SearchPage(suggestion, 200, category: category);

            // Assert
            results.Items.Select(item => item.Name).Should().Contain(suggestion);
        });

        suggestions.Should().BePositive("some typos must be close enough to a type name for the claim to be checked");
    }

    private static string[] ReadTypeNames() {
        List<string> names = [.. _catalog.ListComponentPage(includeObsolete: true, limit: 200).Items.Select(component => component.Name)];
        int? offset = 0;
        while (offset is { } next) {
            var page = _catalog.ListReferencePage(includeObsolete: true, limit: 200, offset: next);
            names.AddRange(page.Items.Select(reference => reference.Name));
            offset = page.NextOffset;
        }

        return [.. names];
    }
}
