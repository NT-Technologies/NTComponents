using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NTComponents.Site.Documentation;
using System.Net;
using System.Text.RegularExpressions;

namespace NTComponents.Site.Prerender;

/// <summary>
///     Renders documentation routes to complete HTML documents, using the published <c>index.html</c> as the template.
/// </summary>
public sealed partial class SitePrerenderer(string _template, Uri _siteUrl) : IAsyncDisposable {
    // Blazor runs this initializer once WebAssembly has loaded. Running it first lets the static components enhance themselves meanwhile.
    private const string EnhanceStaticComponents = """<script type="module">import { afterStarted } from "./_content/NTComponents/NTComponents.lib.module.js"; afterStarted();</script>""";

    // Never started: it only supplies the host services static rendering needs.
    private readonly WebApplication _app = CreateApp();

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _app.DisposeAsync();

    /// <summary>
    ///     Renders a documentation page.
    /// </summary>
    public async Task<string> RenderAsync(DocumentationPage page) {
        var (head, body) = await RenderAppAsync(page.Path);
        var title = TitleRegex().Match(head).Groups[1].Value;
        if (title.Length == 0) {
            throw new InvalidOperationException($"{page.Path} has no page title.");
        }

        var description = WebUtility.HtmlEncode(page.Description);
        var canonicalUrl = new Uri(_siteUrl, page.CanonicalPath);
        return CreateDocument($"""
            {head}
            <meta name="description" content="{description}" />
            <link rel="canonical" href="{canonicalUrl}" />
            <meta property="og:type" content="website" />
            <meta property="og:site_name" content="NTComponents" />
            <meta property="og:title" content="{title}" />
            <meta property="og:description" content="{description}" />
            <meta property="og:url" content="{canonicalUrl}" />
            <meta property="og:image" content="{new Uri(_siteUrl, "/icon-512.png")}" />
            <meta name="twitter:card" content="summary" />
            """, body);
    }

    /// <summary>
    ///     Renders the page served with a 404 status.
    /// </summary>
    public async Task<string> RenderNotFoundAsync() {
        var (head, body) = await RenderAppAsync("/404");
        return CreateDocument($"""{head}<meta name="robots" content="noindex" />""", body);
    }

    private static WebApplication CreateApp() {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddRazorComponents();
        builder.Services.AddNTServices();
        builder.Services.AddNTDebugConsole(options => options.AllowAll());
        builder.Services.AddSingleton<DocumentationCatalog>();
        return builder.Build();
    }

    private async Task<(string Head, string Body)> RenderAppAsync(string path) {
        await using var scope = _app.Services.CreateAsyncScope();
        var navigation = (IHostEnvironmentNavigationManager)scope.ServiceProvider.GetRequiredService<NavigationManager>();
        navigation.Initialize(_siteUrl.AbsoluteUri, new Uri(_siteUrl, path).AbsoluteUri);

        // Not disposed: SkiaSharp's chart views throw from Dispose when they never ran in a browser.
        var renderer = new HtmlRenderer(scope.ServiceProvider, scope.ServiceProvider.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () => {
            var head = await renderer.RenderComponentAsync<HeadOutlet>();
            var body = (await renderer.RenderComponentAsync<App>()).ToHtmlString();
            if (body.Contains("docs-example-failure", StringComparison.Ordinal)) {
                throw new InvalidOperationException($"An example on {path} failed to render.");
            }

            return (head.ToHtmlString(), body);
        });
    }

    private string CreateDocument(string head, string body) {
        var document = Replace(_template, HtmlTagRegex(), "<html lang=\"en\" data-prerendered>");
        document = Replace(document, TitleRegex(), string.Empty);
        document = Replace(document, HeadEndRegex(), $"{head}\n{EnhanceStaticComponents}\n</head>");
        return Replace(document, AppContentRegex(), body);
    }

    private static string Replace(string document, Regex pattern, string value) => pattern.Count(document) == 1
        ? pattern.Replace(document, _ => value)
        : throw new InvalidOperationException($"index.html must contain exactly one match for '{pattern}'.");

    [GeneratedRegex("<html lang=\"en\">")]
    private static partial Regex HtmlTagRegex();

    [GeneratedRegex("<title>(.*?)</title>", RegexOptions.Singleline)]
    private static partial Regex TitleRegex();

    [GeneratedRegex("</head>")]
    private static partial Regex HeadEndRegex();

    [GeneratedRegex("<!-- prerender:start -->.*<!-- prerender:end -->", RegexOptions.Singleline)]
    private static partial Regex AppContentRegex();
}
