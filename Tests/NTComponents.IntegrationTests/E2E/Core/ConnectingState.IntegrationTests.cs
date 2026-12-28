using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace NTComponents.IntegrationTests.Core;

/// <summary>
///     Browser-level coverage that controls the library draws do not look or act usable before Blazor connects.
/// </summary>
[Collection(PlaywrightE2ECollection.Name)]
public class ConnectingState_IntegrationTests : IAsyncLifetime {
    private const string CursorAtScript = "element => { const box = element.getBoundingClientRect(); return getComputedStyle(document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2)).cursor; }";
    private readonly PlaywrightFixture _fixture = new();

    public ValueTask InitializeAsync() => _fixture.InitializeAsync();
    public ValueTask DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task Scheduler_Controls_Show_The_Progress_Cursor_And_Ignore_The_Mouse_And_Tab() {
        await OpenWithoutBlazorAsync("/scheduler");
        var page = _fixture.Page;
        var today = page.Locator(".toolbar button", new() { HasTextString = "Today" });
        var day = page.Locator(".month-day").Nth(10);

        foreach (var control in new[] { today, page.Locator(".more-events"), day, page.Locator(".event").First }) {
            (await CursorAtAsync(control)).Should().Be("progress");
        }

        var restingColor = await BackgroundAsync(day);
        var dayBox = (await day.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(dayBox.X + dayBox.Width / 2, dayBox.Y + dayBox.Height / 2);
        (await BackgroundAsync(day)).Should().Be(restingColor);

        await page.Locator(".nt-scheduler").EvaluateAsync("element => { element.tabIndex = -1; element.focus(); }");
        await page.Keyboard.PressAsync("Tab");
        (await page.EvaluateAsync<bool>("document.activeElement.closest('.nt-scheduler') !== null && !document.activeElement.matches('.nt-scheduler')")).Should().BeFalse();
    }

    [Fact]
    public async Task Scheduler_Colors_And_Layout_Do_Not_Change_When_Blazor_Connects() {
        await OpenWithoutBlazorAsync("/scheduler");
        var before = await DescribeSchedulerAsync();

        await _fixture.Page.UnrouteAsync("**/_framework/blazor.web*.js");
        await _fixture.Page.GotoAsync($"{_fixture.ServerAddress}/scheduler");
        await Expect(_fixture.Page.Locator("button.more-events")).ToBeVisibleAsync(new() { Timeout = 60_000 });

        (await DescribeSchedulerAsync()).Should().Equal(before);
        await Expect(_fixture.Page.Locator("[data-nt-connecting], .toolbar[inert]")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Wizard_Steps_And_Buttons_Show_The_Progress_Cursor() {
        await OpenWithoutBlazorAsync("/nt-wizard");
        var page = _fixture.Page;

        (await CursorAtAsync(page.Locator(".nt-wizard-step-button").Nth(1))).Should().Be("progress");
        (await CursorAtAsync(page.Locator(".nt-wizard-buttons button").First)).Should().Be("progress");
        await Expect(page.Locator(".nt-wizard-step-indicator.current-step")).Not.ToHaveClassAsync(new Regex("invalid-step"));
    }

    [Fact]
    public async Task Grid_Rows_And_Controls_Show_The_Progress_Cursor_While_Links_Stay_Usable() {
        await OpenWithoutBlazorAsync("/expandableGrid");
        var page = _fixture.Page;

        (await CursorAtAsync(page.Locator("tbody td").Nth(1))).Should().Be("progress");
        (await CursorAtAsync(page.Locator("tbody button").First)).Should().Be("progress");
        (await CursorAtAsync(page.Locator("a.pagination-btn[aria-label='Next page']").First)).Should().Be("pointer");
    }

    private async Task OpenWithoutBlazorAsync(string path) {
        await _fixture.Page.RouteAsync("**/_framework/blazor.web*.js", route => route.AbortAsync());
        await _fixture.Page.GotoAsync($"{_fixture.ServerAddress}{path}");
        await Expect(_fixture.Page.Locator("[data-nt-connecting]").First).ToBeVisibleAsync();
    }

    private static async Task<string> CursorAtAsync(ILocator locator) {
        await locator.ScrollIntoViewIfNeededAsync();
        return await locator.EvaluateAsync<string>(CursorAtScript);
    }

    private static Task<string> BackgroundAsync(ILocator locator) => locator.EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor");

    private async Task<string[]> DescribeSchedulerAsync() {
        // The app's navigation rail resizes when its script starts, so take the calendar out of the page layout.
        await _fixture.Page.AddStyleTagAsync(new() { Content = ".nt-scheduler { position: fixed; inset: 0; }" });
        return await _fixture.Page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('.nt-scheduler :is(.toolbar, .toolbar button, .month-day, .event, .more-events)')].map(element => {
                const box = element.getBoundingClientRect();
                const style = getComputedStyle(element);
                return [element.className.replace('event-draggable', '').replace('nt-ripple', '').split(/\s+/).filter(Boolean).join(' '), style.color, style.backgroundColor, Math.round(box.x), Math.round(box.y), Math.round(box.width), Math.round(box.height)].join('|');
            })
            """);
    }
}
