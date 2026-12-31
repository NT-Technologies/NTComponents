using NTComponents.MCP.Catalog;
using NTComponents.MCP.Contracts;
using NTComponents.Site.Documentation;

namespace NTComponents.PropertyTests.Site;

// Exhaustive over both catalogs rather than random. It is here because this is the only test project that references both the MCP server and the site.
public class McpDocumentationUrls_PropertyTests {
    private static readonly NTComponentsCatalog _catalog = new();
    private static readonly HashSet<string> _sitePaths = new DocumentationCatalog().Pages.Select(page => page.Path).ToHashSet(StringComparer.Ordinal);

    [Fact]
    public void EveryDocumentationUrl_IsAPageOfTheSite() {
        // Arrange
        var urls = ReadUrls();

        // Act
        var missing = urls.Where(result => result.Url is not null && !_sitePaths.Contains(new Uri(result.Url).AbsolutePath)).Select(result => result.Url);

        // Assert
        string.Join(" ", missing).Should().BeEmpty();
    }

    [Fact]
    public void ATypeWithoutADocumentationUrl_HasNoPageOnTheSite() {
        // Arrange
        var site = new DocumentationCatalog();

        // Act
        var withPage = ReadUrls().Where(result => result.Url is null && site.GetTypeUrl(result.FullName) is not null).Select(result => result.FullName);

        // Assert
        string.Join(" ", withPage).Should().BeEmpty();
    }

    private static List<(string FullName, string? Url)> ReadUrls() {
        List<(string FullName, string? Url)> urls = [];
        int? offset = 0;
        while (offset is { } next) {
            var page = _catalog.ListComponentPage(includeObsolete: true, limit: 200, offset: next);
            urls.AddRange(page.Items.Select(item => (item.FullName, item.DocumentationUrl)));
            offset = page.NextOffset;
        }

        offset = 0;
        while (offset is { } next) {
            var page = _catalog.ListReferencePage(includeObsolete: true, limit: 200, offset: next);
            urls.AddRange(page.Items.Select(item => (item.FullName, item.DocumentationUrl)));
            offset = page.NextOffset;
        }

        return urls;
    }
}
