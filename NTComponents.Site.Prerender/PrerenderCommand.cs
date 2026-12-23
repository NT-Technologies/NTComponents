using NTComponents.Site.Documentation;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace NTComponents.Site.Prerender;

/// <summary>
///     Turns a published NTComponents.Site into static HTML: one <c>index.html</c> per route, a <c>404.html</c>, and a <c>sitemap.xml</c>.
/// </summary>
internal static class PrerenderCommand {
    private static async Task<int> Main(string[] args) {
        if (args.Length != 2 || !Uri.TryCreate(args[1], UriKind.Absolute, out var siteUrl)) {
            Console.Error.WriteLine("Usage: NTComponents.Site.Prerender <published-wwwroot> <site-url>");
            return 2;
        }

        var root = Path.GetFullPath(args[0]);
        await using var renderer = new SitePrerenderer(await File.ReadAllTextAsync(Path.Combine(root, "index.html")), siteUrl);
        var pages = new DocumentationCatalog().Pages.ToArray();

        foreach (var page in pages) {
            await WriteAsync(Path.Combine(root, page.Path.Trim('/'), "index.html"), await renderer.RenderAsync(page));
        }

        await WriteAsync(Path.Combine(root, "404.html"), await renderer.RenderNotFoundAsync());
        await WriteAsync(Path.Combine(root, "sitemap.xml"), CreateSitemap(pages, siteUrl));

        Console.WriteLine($"Prerendered {pages.Length} pages into {root}.");
        return 0;
    }

    private static string CreateSitemap(IEnumerable<DocumentationPage> pages, Uri siteUrl) {
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var urls = pages.Where(page => page.Path == page.CanonicalPath).Select(page => new XElement(ns + "url", new XElement(ns + "loc", new Uri(siteUrl, page.Path))));
        return $"<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n{new XElement(ns + "urlset", urls)}\n";
    }

    // Publishing already compressed the original index.html, so its .br and .gz copies are stale once the page is rewritten.
    private static async Task WriteAsync(string path, string content) {
        var bytes = Encoding.UTF8.GetBytes(content);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, bytes);
        File.Delete($"{path}.br");

        await using var gzip = new GZipStream(File.Create($"{path}.gz"), CompressionLevel.SmallestSize);
        await gzip.WriteAsync(bytes);
    }
}
