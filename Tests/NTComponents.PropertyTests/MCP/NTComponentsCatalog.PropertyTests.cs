using NTComponents.MCP.Catalog;

namespace NTComponents.PropertyTests.MCP;

public class NTComponentsCatalog_PropertyTests {
    private static readonly NTComponentsCatalog _catalog = new();

    [Fact]
    public void SearchPages_TogetherReturnEveryResultOnceInOrder() {
        Gen.Select(Gen.OneOf("button", "NT", "grid sort", "color", "nothing-matches-this"), Gen.Int[1, 200]).Sample((query, limit) => {
            // Arrange
            var expected = ReadPages(query, 200);

            // Act
            var paged = ReadPages(query, limit);

            // Assert
            paged.Should().Equal(expected).And.OnlyHaveUniqueItems();
        }, iter: 20); // Each case searches the whole catalog, which is slow.
    }

    private static List<string> ReadPages(string query, int limit) {
        List<string> names = [];
        int? offset = 0;
        while (offset is { } next) {
            var page = _catalog.SearchPage(query, limit, next);
            page.Items.Count.Should().BeLessThanOrEqualTo(limit);
            names.AddRange(page.Items.Select(item => $"{item.Category} {item.FullName}"));
            offset = page.NextOffset;
        }

        return names;
    }
}
