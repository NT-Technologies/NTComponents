using Microsoft.Playwright;

namespace NTComponents.IntegrationTests.Form;

/// <summary>
///     Turns the mouse wheel over a focused number input. Left alone, the browser steps the number, and a typed amount changes unnoticed.
/// </summary>
[Collection(PlaywrightE2ECollection.Name)]
public class NTInputNumericWheel_IntegrationTests : IAsyncLifetime {
    private PlaywrightFixture? _fixture;
    private IPage _page = null!;

    public async ValueTask InitializeAsync() {
        _fixture = new PlaywrightFixture();
        await _fixture.InitializeAsync();
        _page = _fixture.Page;
        // Short enough that every page here scrolls.
        await _page.SetViewportSizeAsync(1280, 400);
    }

    public async ValueTask DisposeAsync() {
        if (_fixture is not null) {
            await _fixture.DisposeAsync();
        }
    }

    [Theory]
    [InlineData("server", "amount")]
    [InlineData("server", "live-amount")]
    [InlineData("wasm", "amount")]
    [InlineData("wasm", "live-amount")]
    public async Task Wheel_Over_Focused_Input_Scrolls_The_Page_And_Keeps_The_Value(string mode, string field) {
        // Arrange
        await OpenInteractiveAsync(mode);
        var input = _page.Locator($"#{mode}-{field}");
        await input.FillAsync("100");

        // Act
        await ScrollDownOverAsync(input);

        // Assert
        await Assertions.Expect(input).ToHaveValueAsync("100");
        await Assertions.Expect(_page.GetByTestId($"{mode}-bound")).ToContainTextAsync($"{field.Replace('-', ' ')} 100", new() { IgnoreCase = true });
    }

    // The link replaces the page through enhanced navigation, so the script loaded with the first page must serve the second.
    [Fact]
    public async Task Wheel_Over_Focused_Input_On_A_Static_Page_Keeps_The_Posted_Value() {
        // Arrange
        await OpenInteractiveAsync("server");
        await _page.EvaluateAsync("window.ntSamePage = true");
        await _page.GetByRole(AriaRole.Link, new() { Name = "Unreadable input (static)" }).ClickAsync();
        var input = _page.Locator("#static-amount");
        await input.FillAsync("100");
        (await _page.EvaluateAsync<bool>("window.ntSamePage === true")).Should().BeTrue("the navigation must be an enhanced one");

        // Act
        await ScrollDownOverAsync(input);

        // Assert
        await Assertions.Expect(input).ToHaveValueAsync("100");
        await input.PressAsync("Enter");
        await Assertions.Expect(_page.GetByTestId("static-result")).ToHaveTextAsync("Saved amount 100, seats 2, date none");
    }

    [Fact]
    public async Task Arrow_Keys_Still_Step_The_Value_After_A_Wheel_Scroll() {
        // Arrange
        await OpenInteractiveAsync("server");
        var input = _page.Locator("#server-amount");
        await input.FillAsync("100");
        await ScrollDownOverAsync(input);

        // Act
        await input.PressAsync("ArrowUp");
        await input.PressAsync("ArrowUp");
        await input.PressAsync("ArrowDown");

        // Assert
        await Assertions.Expect(input).ToHaveValueAsync("101");
    }

    private async Task OpenInteractiveAsync(string mode) {
        await _page.GotoAsync($"{_fixture!.ServerAddress}/unreadable-input", new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
        await Assertions.Expect(_page.GetByTestId($"{mode}-runtime")).ToContainTextAsync("interactive", new LocatorAssertionsToContainTextOptions { Timeout = 30000 });
    }

    // A browser that steps the number does not scroll the page, so returning with the value kept means the page scrolled.
    private async Task ScrollDownOverAsync(ILocator input) {
        await input.EvaluateAsync("element => { element.scrollIntoView({ block: 'center' }); element.focus({ preventScroll: true }); }");
        var box = (await input.BoundingBoxAsync())!;
        var value = await input.InputValueAsync();
        await _page.Mouse.MoveAsync(box.X + (box.Width / 2), box.Y + (box.Height / 2));
        await _page.Mouse.WheelAsync(0, 100);
        await _page.WaitForFunctionAsync("([element, top, value]) => element.value !== value || element.getBoundingClientRect().top !== top", new object[] { (await input.ElementHandleAsync())!, box.Y, value });
    }
}
