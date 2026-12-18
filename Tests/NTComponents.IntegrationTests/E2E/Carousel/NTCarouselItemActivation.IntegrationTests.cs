using Microsoft.Playwright;

namespace NTComponents.IntegrationTests.Carousel;

/// <summary>
///     Links and clickable items inside a carousel take ordinary clicks and taps, while a press that moves still drags the
///     carousel. Uses the center-aligned hero demos on /carousel, whose centered item peeks a neighbor on each side.
/// </summary>
[Collection(PlaywrightE2ECollection.Name)]
public sealed class NTCarouselItemActivation_IntegrationTests : IAsyncLifetime {
    private const string LinksSection = "section[data-layout-example='center-hero-links']";
    private const string ClickableSection = "section[data-layout-example='center-hero']";
    private readonly PlaywrightFixture _fixture = new();
    private IPage Page => _fixture.Page;

    public ValueTask InitializeAsync() => _fixture.InitializeAsync();

    public ValueTask DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task CenteredItemLink_IsTheTopmostElementUnderThePointer() {
        await CarouselTestPage.OpenWithSecondItemCenteredAsync(Page, _fixture.ServerAddress);
        var point = await CarouselTestPage.LinkPointAsync(Page, 1, trailing: true);

        var hit = await Page.EvaluateAsync<string>("([x, y]) => { const element = document.elementFromPoint(x, y); return element?.closest('a')?.getAttribute('href') ?? element?.tagName ?? 'nothing'; }", new[] { point.X, point.Y });

        hit.Should().Be("#carousel-link-2", "a neighboring item's invisible box must not cover the centered item");
    }

    [Fact]
    public async Task MouseClickOnTheCenteredItemsLink_OpensIt() {
        await CarouselTestPage.OpenWithSecondItemCenteredAsync(Page, _fixture.ServerAddress);
        var point = await CarouselTestPage.LinkPointAsync(Page, 1, trailing: true);

        await Page.Mouse.ClickAsync(point.X, point.Y);

        (await CarouselTestPage.WaitForHashAsync(Page, "#carousel-link-2")).Should().Be("#carousel-link-2");
    }

    [Fact]
    public async Task MouseDragFromTheItemText_MovesToTheNextItemWithoutOpeningAnything() {
        await CarouselTestPage.OpenWithSecondItemCenteredAsync(Page, _fixture.ServerAddress);
        var start = await CarouselTestPage.CenterOfAsync(Page, $"{LinksSection} [data-carousel-item]:nth-child(2) .item-label strong");

        await DragAsync(start, CarouselTestPage.DragToNextItem);

        await CarouselTestPage.WaitForStatusAsync(Page, LinksSection, "Settled item: 3");
        (await CarouselTestPage.WaitForHashAsync(Page, "#carousel-link-2")).Should().BeEmpty();
    }

    // The leading end of the link is clear of the neighbor, so the press lands on the link itself and could start a native link drag.
    [Fact]
    public async Task MouseDragFromTheLink_DragsWithoutOpeningTheLink() {
        await CarouselTestPage.OpenWithSecondItemCenteredAsync(Page, _fixture.ServerAddress);
        var start = await CarouselTestPage.LinkPointAsync(Page, 1, trailing: false);

        await DragAsync(start, CarouselTestPage.DragToNextItem);

        await CarouselTestPage.WaitForStatusAsync(Page, LinksSection, "Settled item: 3");
        (await CarouselTestPage.WaitForHashAsync(Page, "#carousel-link-2")).Should().BeEmpty();
    }

    [Fact]
    public async Task MouseClickOnAClickableItem_FiresItsOnClick() {
        await CarouselTestPage.OpenAsync(Page, _fixture.ServerAddress, ClickableSection);
        var point = await CarouselTestPage.CenterOfAsync(Page, $"{ClickableSection} [data-carousel-item]:nth-child(1) .item-label strong");

        await Page.Mouse.ClickAsync(point.X, point.Y);

        await CarouselTestPage.WaitForStatusAsync(Page, ClickableSection, "Activated: Recent highlights");
    }

    [Fact]
    public async Task Keyboard_ArrowKeysMoveBetweenItemsAndEnterOpensAFocusedLink() {
        await CarouselTestPage.OpenAsync(Page, _fixture.ServerAddress, LinksSection);

        await Page.Locator($"{LinksSection} [data-carousel-item]").First.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await CarouselTestPage.WaitForStatusAsync(Page, LinksSection, "Settled item: 2");
        await Page.Locator($"{LinksSection} a[href='#carousel-link-2']").FocusAsync();
        await Page.Keyboard.PressAsync("Enter");

        (await CarouselTestPage.WaitForHashAsync(Page, "#carousel-link-2")).Should().Be("#carousel-link-2");
    }

    // A real mouse drag: press, move past the 6px threshold in small steps, release.
    private async Task DragAsync((float X, float Y) start, float distance) {
        await Page.Mouse.MoveAsync(start.X, start.Y);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(start.X + distance, start.Y, new MouseMoveOptions { Steps = 12 });
        await Page.Mouse.UpAsync();
    }
}
