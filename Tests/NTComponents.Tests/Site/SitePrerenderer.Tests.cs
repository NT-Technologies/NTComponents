using NTComponents.Site.Documentation;
using NTComponents.Site.Prerender;

namespace NTComponents.Tests.Site;

public sealed class SitePrerenderer_Tests : IAsyncDisposable {
    private const string Template = """<html lang="en"><head><title>NTComponents</title></head><body><div id="app"><!-- prerender:start -->Loading<!-- prerender:end --></div></body></html>""";
    private static readonly Uri SiteUrl = new("https://docs.test/");
    private readonly SitePrerenderer _renderer = new(Template, SiteUrl);

    public ValueTask DisposeAsync() => _renderer.DisposeAsync();

    [Fact]
    public async Task RenderAsync_RendersContentAndMetadata_ForEveryPage() {
        var pages = new DocumentationCatalog().Pages.ToArray();
        pages.Select(page => page.Path).Should().OnlyHaveUniqueItems().And.Contain(["/", "/getting-started", "/components/ntbutton", "/components/ntchart"]);

        foreach (var page in pages) {
            var html = await _renderer.RenderAsync(page);

            html.Should().Contain("<h1", page.Path).And.NotContain("Loading<!--", page.Path).And.NotContain("not found | NTComponents", page.Path);
            html.Should().Contain($"<link rel=\"canonical\" href=\"{new Uri(SiteUrl, page.CanonicalPath)}\" />", page.Path);
            page.Description.Length.Should().BeInRange(20, 160, page.Path);
        }
    }

    [Fact]
    public async Task RenderAsync_KeepsTheThemeInTheStaticHead_AndMarksTheDocument() {
        var html = await _renderer.RenderAsync(new DocumentationCatalog().Pages.First());

        html.Should().StartWith("<html lang=\"en\" data-prerendered>");
        html[..html.IndexOf("</head>", StringComparison.Ordinal)].Should().Contain("id=\"nt-theme-config\"").And.Contain("<title>NTComponents | Material 3 components for Blazor</title>");
    }

    [Fact]
    public void Pages_PointDependentComponentsAtTheirParentPage() =>
        new DocumentationCatalog().Pages.Single(page => page.Path == "/components/ntaccordionitem").CanonicalPath.Should().Be("/components/ntaccordion");

    [Fact]
    public async Task RenderNotFoundAsync_IsNotIndexed() {
        var html = await _renderer.RenderNotFoundAsync();

        html.Should().Contain("<title>Page not found | NTComponents</title>").And.Contain("<meta name=\"robots\" content=\"noindex\" />").And.NotContain("rel=\"canonical\"");
    }

    [Fact]
    public async Task RenderAsync_Throws_WhenTheTemplateHasNoContentMarkers() {
        await using var renderer = new SitePrerenderer(Template.Replace("prerender:start", "removed", StringComparison.Ordinal), SiteUrl);

        await renderer.Invoking(target => target.RenderAsync(new DocumentationPage("/", "Description"))).Should().ThrowAsync<InvalidOperationException>().WithMessage("*prerender:start*");
    }
}
