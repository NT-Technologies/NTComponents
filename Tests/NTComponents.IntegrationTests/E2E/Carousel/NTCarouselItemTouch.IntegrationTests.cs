using Microsoft.Playwright;

namespace NTComponents.IntegrationTests.Carousel;

/// <summary>Touch taps and swipes on the center-aligned hero with links.</summary>
[Collection(PlaywrightE2ECollection.Name)]
public sealed class NTCarouselItemTouch_IntegrationTests : IAsyncLifetime {
    private const string LinksSection = "section[data-layout-example='center-hero-links']";
    private readonly PlaywrightFixture _fixture = new(new() { HasTouch = true });
    private IPage Page => _fixture.Page;

    public ValueTask InitializeAsync() => _fixture.InitializeAsync();

    public ValueTask DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task TapOnTheCenteredItemsLink_OpensIt() {
        await CarouselTestPage.OpenWithSecondItemCenteredAsync(Page, _fixture.ServerAddress);
        var point = await CarouselTestPage.LinkPointAsync(Page, 1, trailing: true);

        await Page.Touchscreen.TapAsync(point.X, point.Y);

        (await CarouselTestPage.WaitForHashAsync(Page, "#carousel-link-2")).Should().Be("#carousel-link-2");
    }

    [Fact]
    public async Task SwipeStartingOnTheLink_ScrollsToTheNextItemWithoutOpeningIt() {
        await CarouselTestPage.OpenWithSecondItemCenteredAsync(Page, _fixture.ServerAddress);
        var start = await CarouselTestPage.LinkPointAsync(Page, 1, trailing: false);
        var cdp = await _fixture.Context.NewCDPSessionAsync(Page);

        // A finger moving 420px toward the start in 12 frames; the browser scrolls the viewport natively.
        await TouchAsync(cdp, "touchStart", start.X, start.Y);
        for (var step = 1; step <= 12; step++) {
            await TouchAsync(cdp, "touchMove", start.X - (step * 35), start.Y);
            await Page.WaitForTimeoutAsync(16);
        }
        await TouchAsync(cdp, "touchEnd", start.X - 420, start.Y);

        await CarouselTestPage.WaitForStatusAsync(Page, LinksSection, "Settled item: 3");
        (await CarouselTestPage.WaitForHashAsync(Page, "#carousel-link-2")).Should().BeEmpty();
    }

    private static Task TouchAsync(ICDPSession cdp, string type, float x, float y) => cdp.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object> {
        ["type"] = type,
        ["touchPoints"] = type == "touchEnd" ? Array.Empty<object>() : new object[] { new Dictionary<string, object> { ["x"] = x, ["y"] = y } }
    });
}
