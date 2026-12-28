using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace NTComponents.Tests.Pagination;

public class NTPagination_Tests : BunitContext {
    private const string _template = "https://example.test/items?page={page}";

    private IRenderedComponent<NTPagination> RenderPagination(Action<ComponentParameterCollectionBuilder<NTPagination>>? configure = null, bool interactive = true, string template = _template, int totalItemCount = 95, int pageSize = 10) {
        SetRendererInfo(new RendererInfo(interactive ? "Server" : "Static", interactive));
        return Render<NTPagination>(parameters => {
            parameters.Add(p => p.PageHrefTemplate, template).Add(p => p.TotalItemCount, totalItemCount).Add(p => p.PageSize, pageSize);
            configure?.Invoke(parameters);
        });
    }

    [Fact]
    public void Links_FillThePageNumberIntoTheTemplateAndClampToTheLastPage() {
        var cut = RenderPagination(p => p.Add(x => x.PageIndex, 9));

        cut.FindAll("a.pagination-btn[aria-label^='Page']").Select(a => a.TextContent).Should().Equal("6", "7", "8", "9", "10");
        cut.Find("a[aria-current='page']").GetAttribute("href").Should().Be("https://example.test/items?page=10");
        cut.Find("a[aria-label='Next page']").GetAttribute("href").Should().Be("https://example.test/items?page=10");
        cut.Find("a[aria-label='Next page']").GetAttribute("aria-disabled").Should().Be("true");
        cut.Find("a[aria-label='First page']").GetAttribute("href").Should().Be("https://example.test/items?page=1");
    }

    [Fact]
    public void EscapedPlaceholder_FromGetUriWithQueryParameter_IsFilledIn() {
        var cut = RenderPagination(interactive: false, template: "https://example.test/items?page=%7Bpage%7D");

        cut.Find("a[aria-label='Next page']").GetAttribute("href").Should().Be("https://example.test/items?page=2");
        cut.Find("select[aria-label='Go to page']").GetAttribute("data-nt-page-href").Should().Be("https://example.test/items?page={page}");
    }

    [Fact]
    public void ClickingAPage_RaisesItsIndexButNotForTheCurrentPage() {
        var picked = new List<int>();
        var cut = RenderPagination(p => p.Add(x => x.PageIndex, 2).Add(x => x.PageIndexChanged, EventCallback.Factory.Create<int>(this, picked.Add)));

        cut.Find("a[aria-label='Page 4']").Click();
        cut.Find("a[aria-current='page']").Click();
        cut.Find("a[aria-label='Last page']").Click();

        picked.Should().Equal(3, 9);
    }

    [Fact]
    public void PageSizePicker_OffersTheCurrentSizeAndRaisesThePick() {
        var picked = new List<int>();
        var cut = RenderPagination(p => p
            .Add(x => x.PageSizeOptions, new[] { 25, 10, 0 })
            .Add(x => x.PageSizeChanged, EventCallback.Factory.Create<int>(this, picked.Add)), pageSize: 15);

        cut.FindAll(".nt-pagination-page-size option").Select(option => option.TextContent).Should().Equal("10", "15", "25");
        cut.Find(".nt-pagination-page-size select").Change("25");

        picked.Should().Equal(25);
    }

    [Fact]
    public void WithoutPageSizeOptions_HidesThePicker() {
        var cut = RenderPagination();

        cut.FindAll(".nt-pagination-page-size").Should().BeEmpty();
    }

    [Fact]
    public void StaticRendering_UsesPageSizeLinksWhenABuilderIsGiven() {
        var cut = RenderPagination(p => p.Add(x => x.PageSizeOptions, new[] { 10, 25 }).Add(x => x.PageSizeHref, size => $"/items?size={size}"), interactive: false);

        cut.FindAll(".nt-pagination-page-size a").Select(a => a.GetAttribute("href")).Should().Equal("/items?size=10", "/items?size=25");
        cut.Find(".nt-pagination-page-size a[aria-current='true']").TextContent.Should().Be("10");
        cut.Find("a[aria-label='Next page']").HasAttribute("data-enhance-nav").Should().BeFalse();
    }

    [Fact]
    public void StaticRendering_ShowsThePageSizeAsTextWithoutABuilder() {
        var cut = RenderPagination(p => p.Add(x => x.PageSizeOptions, new[] { 10, 25 }), interactive: false);

        cut.FindAll(".nt-pagination-page-size span").Select(span => span.TextContent).Should().Equal("Rows per page", "10");
        cut.FindAll(".nt-pagination-page-size select").Should().BeEmpty();
    }

    [Fact]
    public void WhileConnecting_ThePageSizeSelectIsInertInsteadOfDisabled() {
        var cut = RenderPagination(p => p.SetAssignedRenderMode(RenderMode.InteractiveServer).Add(x => x.PageSizeOptions, new[] { 10, 25 }), interactive: false);

        var select = cut.Find(".nt-pagination-page-size select");
        select.HasAttribute("inert").Should().BeTrue();
        select.HasAttribute("disabled").Should().BeFalse();
        cut.FindAll("a.pagination-btn").Should().NotBeEmpty().And.OnlyContain(a => a.HasAttribute("href") && !a.HasAttribute("inert"));
        cut.Find("select[aria-label='Go to page']").HasAttribute("inert").Should().BeFalse();
    }

    [Fact]
    public void WhileConnecting_PageSizeLinksWorkWhenABuilderIsGiven() {
        var cut = RenderPagination(p => p.SetAssignedRenderMode(RenderMode.InteractiveServer).Add(x => x.PageSizeOptions, new[] { 10, 25 }).Add(x => x.PageSizeHref, size => $"/items?size={size}"), interactive: false);

        cut.FindAll(".nt-pagination-page-size a").Should().HaveCount(2);
    }

    [Fact]
    public void OnceConnected_ThePageSizeSelectIsNotInert() {
        var cut = RenderPagination(p => p.Add(x => x.PageSizeOptions, new[] { 10, 25 }));

        cut.Find(".nt-pagination-page-size select").HasAttribute("inert").Should().BeFalse();
    }

    [Fact]
    public void NoItems_ShowsOnlyTheDisabledNavigationLinks() {
        var cut = RenderPagination(totalItemCount: 0);

        cut.FindAll("a.pagination-btn").Select(a => a.GetAttribute("aria-label")).Should().Equal("First page", "Previous page", "Next page", "Last page");
        cut.FindAll("a.pagination-btn").Should().OnlyContain(a => a.GetAttribute("aria-disabled") == "true");
        cut.FindAll(".nt-pagination-page-jump").Should().BeEmpty();
    }
}
