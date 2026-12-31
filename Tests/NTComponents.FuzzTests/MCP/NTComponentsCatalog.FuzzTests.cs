using NTComponents.MCP.Catalog;
using System.Text;

namespace NTComponents.FuzzTests.MCP;

/// <summary>Search text comes from any client of the public MCP server: it searches, or fails with <see cref="CatalogValidationException" />. Any other exception is a finding.</summary>
internal static class NTComponentsCatalog_FuzzTests {
    private static readonly NTComponentsCatalog _catalog = new();

    public static void Search(ReadOnlySpan<byte> data) {
        try {
            _catalog.SearchPage(Encoding.UTF8.GetString(data));
        }
        catch (CatalogValidationException) {
        }
    }
}
