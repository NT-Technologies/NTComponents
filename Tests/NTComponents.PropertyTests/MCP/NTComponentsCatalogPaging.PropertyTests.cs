using NTComponents.MCP.Catalog;

namespace NTComponents.PropertyTests.MCP;

public class NTComponentsCatalogPaging_PropertyTests {
    private static readonly NTComponentsCatalog _catalog = new();

    // Small limits, which give many pages, beside the largest one.
    private static readonly Gen<int> _limit = Gen.OneOf(Gen.Int[1, 5], Gen.Int[1, 200], Gen.Const(200));
    private static readonly Gen<string?> _query = Gen.OneOf<string?>(null, "button", "NT", "grid sort", "color", "nothing-matches-this");

    [Fact]
    public void ComponentPages_TogetherReturnEveryComponentOnceInOrder() {
        Gen.Select(_query, Gen.OneOf<string?>(null, "Buttons", "Form", "grid", "Missing"), Gen.Bool, _limit).Sample((query, folder, includeObsolete, limit) => {
            // Arrange
            var unpaged = _catalog.ListComponentPage(query, folder, includeObsolete, 200);
            unpaged.NextOffset.Should().BeNull("one page holds every component");

            // Act
            List<string> paged = [];
            int? offset = 0;
            while (offset is { } next) {
                var page = _catalog.ListComponentPage(query, folder, includeObsolete, limit, next);
                page.Items.Count.Should().BeLessThanOrEqualTo(limit);
                paged.AddRange(page.Items.Select(item => item.FullName));
                offset = page.NextOffset;
            }

            // Assert
            paged.Should().Equal(unpaged.Items.Select(item => item.FullName)).And.OnlyHaveUniqueItems();
        });
    }

    [Fact]
    public void ReferencePages_TogetherReturnEveryReferenceOnceInOrder() {
        Gen.Select(_query, Gen.OneOf<string?>(null, "Enum", "helper"), Gen.OneOf<string?>(null, "ComponentApi", "libraryapi"), Gen.Bool, Gen.OneOf(Gen.Int[7, 30], Gen.Int[7, 200])).Sample((query, kind, scope, includeObsolete, limit) => {
            // Arrange
            List<string> expected = [];
            int? offset = 0;
            while (offset is { } next) {
                var page = _catalog.ListReferencePage(query, kind, scope, includeObsolete, 200, next);
                expected.AddRange(page.Items.Select(item => item.FullName));
                offset = page.NextOffset;
            }

            // Act
            List<string> paged = [];
            offset = 0;
            while (offset is { } next) {
                var page = _catalog.ListReferencePage(query, kind, scope, includeObsolete, limit, next);
                page.Items.Count.Should().BeLessThanOrEqualTo(limit);
                paged.AddRange(page.Items.Select(item => item.FullName));
                offset = page.NextOffset;
            }

            // Assert
            paged.Should().Equal(expected).And.OnlyHaveUniqueItems();
        });
    }
}
