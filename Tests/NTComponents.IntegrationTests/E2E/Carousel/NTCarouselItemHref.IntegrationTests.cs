using Microsoft.Playwright;

namespace NTComponents.IntegrationTests.Carousel;

/// <summary>
///     An item with Href is a link as a whole: a click or Enter opens it, and a drag still only moves the carousel. Uses the
///     "Items as links" center-aligned hero on /carousel, whose centered item peeks a neighbor on each side.
/// </summary>
[Collection(PlaywrightE2ECollection.Name)]
public sealed class NTCarouselItemHref_IntegrationTests : IAsyncLifetime {
    private const string HrefSection = "section[data-layout-example='center-hero-href']";
    private readonly PlaywrightFixture _fixture = new();
    private IPage Page => _fixture.Page;

    public ValueTask InitializeAsync() => _fixture.InitializeAsync();

    public ValueTask DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task MouseClickOnTheCenteredItem_OpensItsHref() {
        await CarouselTestPage.OpenWithSecondItemCenteredAsync(Page, _fixture.ServerAddress, HrefSection);
        var point = await CarouselTestPage.LinkPointAsync(Page, 1, trailing: true, HrefSection);

        await Page.Mouse.ClickAsync(point.X, point.Y);

        (await CarouselTestPage.WaitForHashAsync(Page, "#item-href-2")).Should().Be("#item-href-2");
    }

    [Fact]
    public async Task MouseDragAcrossTheCenteredItem_MovesToTheNextItemWithoutOpeningIt() {
        await CarouselTestPage.OpenWithSecondItemCenteredAsync(Page, _fixture.ServerAddress, HrefSection);
        var start = await CarouselTestPage.LinkPointAsync(Page, 1, trailing: false, HrefSection);

        await Page.Mouse.MoveAsync(start.X, start.Y);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(start.X + CarouselTestPage.DragToNextItem, start.Y, new MouseMoveOptions { Steps = 12 });
        await Page.Mouse.UpAsync();

        await CarouselTestPage.WaitForStatusAsync(Page, HrefSection, "Settled item: 3");
        (await CarouselTestPage.WaitForHashAsync(Page, "#item-href-2")).Should().BeEmpty();
    }

    [Fact]
    public async Task EnterOnAFocusedItem_OpensItsHref() {
        await CarouselTestPage.OpenAsync(Page, _fixture.ServerAddress, HrefSection);

        await Page.Locator($"{HrefSection} [data-carousel-item]").First.FocusAsync();
        await Page.Keyboard.PressAsync("Enter");

        (await CarouselTestPage.WaitForHashAsync(Page, "#item-href-1")).Should().Be("#item-href-1");
    }

    [Fact]
    public async Task ItemWithTargetBlank_OpensItsHrefInANewPage() {
        await CarouselTestPage.OpenAsync(Page, _fixture.ServerAddress, HrefSection);
        await Page.Locator($"{HrefSection} [data-carousel-item]").First.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Page.Keyboard.PressAsync("ArrowRight");
        await CarouselTestPage.WaitForStatusAsync(Page, HrefSection, "Settled item: 3");

        var popup = await Page.Context.RunAndWaitForPageAsync(() => Page.Keyboard.PressAsync("Enter"));

        popup.Url.Should().EndWith("#item-href-3");
    }
}
