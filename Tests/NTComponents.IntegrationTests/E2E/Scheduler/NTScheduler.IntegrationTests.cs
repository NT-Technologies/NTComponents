using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace NTComponents.IntegrationTests.Scheduler;

/// <summary>
///     Browser-level coverage for what stays in view while the scheduler scrolls.
/// </summary>
[Collection(PlaywrightE2ECollection.Name)]
public class NTScheduler_IntegrationTests : IAsyncLifetime {
    private PlaywrightFixture _fixture = null!;

    public async ValueTask InitializeAsync() {
        _fixture = new PlaywrightFixture();
        await _fixture.InitializeAsync();
    }

    public async ValueTask DisposeAsync() => await _fixture.DisposeAsync();

    [Theory]
    [InlineData("Week", ".agenda-header", 390)]
    [InlineData("Month", ".month-weekdays .weekday-heading:last-child", 390)]
    [InlineData("Week", ".agenda-header", 1280)]
    public async Task Toolbar_And_Headings_Stay_In_View_When_The_Calendar_Scrolls(string view, string headingSelector, int viewportWidth) {
        var page = _fixture.Page;
        await page.SetViewportSizeAsync(viewportWidth, 844);
        await page.GotoAsync($"{_fixture.ServerAddress}/scheduler", new() { WaitUntil = WaitUntilState.NetworkIdle });

        var scheduler = page.Locator(".nt-scheduler");
        await Expect(scheduler).ToHaveAttributeAsync("data-nt-scheduler", "true");
        await scheduler.Locator(".view-switcher").GetByText(view, new() { Exact = true }).ClickAsync();
        await Expect(scheduler).ToHaveClassAsync(new System.Text.RegularExpressions.Regex($"nt-scheduler-view-{view.ToLowerInvariant()}"));
        await scheduler.EvaluateAsync("element => { element.style.blockSize = '560px'; element.style.inlineSize = `${Math.min(element.clientWidth, 700)}px`; element.scrollIntoView(); }");

        var box = (await scheduler.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + (box.Width / 2), box.Y + box.Height - 60);
        await page.Mouse.WheelAsync(5000, 150);
        await page.WaitForFunctionAsync(
            """
            () => {
                const scheduler = document.querySelector('.nt-scheduler');
                return [scheduler, ...scheduler.querySelectorAll('*')].some(element => element.scrollLeft > 0 && element.scrollTop > 0);
            }
            """);

        var toolbar = (await scheduler.Locator(".toolbar").BoundingBoxAsync())!;
        var heading = (await scheduler.Locator(headingSelector).BoundingBoxAsync())!;
        box = (await scheduler.BoundingBoxAsync())!;

        toolbar.X.Should().BeGreaterThanOrEqualTo(box.X, "the toolbar must not slide out with the calendar");
        (toolbar.X + toolbar.Width).Should().BeLessThanOrEqualTo(box.X + box.Width);
        toolbar.Y.Should().BeGreaterThanOrEqualTo(box.Y);
        heading.Y.Should().BeGreaterThanOrEqualTo(toolbar.Y + toolbar.Height, "the toolbar must not cover the day headings");

        // Halfway between the toolbar and the headings there must be only the scheduler itself, never calendar content.
        var showsContentAboveHeadings = await scheduler.EvaluateAsync<bool>(
            "(element, y) => { const box = element.getBoundingClientRect(); return [.1, .5, .9].some(part => document.elementFromPoint(box.x + box.width * part, y) !== element); }",
            (toolbar.Y + toolbar.Height + heading.Y) / 2);
        showsContentAboveHeadings.Should().BeFalse();
    }

    [Fact]
    public async Task Hour_Labels_Hide_Events_And_Focus_Ring_Scrolled_Behind_Them() {
        var page = _fixture.Page;
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync($"{_fixture.ServerAddress}/scheduler", new() { WaitUntil = WaitUntilState.NetworkIdle });

        var scheduler = page.Locator(".nt-scheduler");
        await Expect(scheduler).ToHaveAttributeAsync("data-nt-scheduler", "true");
        await scheduler.Locator(".view-switcher").GetByText("Week", new() { Exact = true }).ClickAsync();
        // Wide days let even the last day of the week scroll behind the hour labels, whatever today is.
        await scheduler.EvaluateAsync("element => { element.style.blockSize = '560px'; element.style.setProperty('--nt-scheduler-day-min-width', '500px'); element.scrollIntoView(); }");

        // The arrow key makes the browser draw the focus ring, on the slot at the same hour as the event.
        var timedEvent = scheduler.Locator(".event-timed").First;
        await timedEvent.EvaluateAsync(
            """
            event => {
                const day = event.closest('.timed-day');
                const hour = Math.floor(parseFloat(event.style.getPropertyValue('--event-start-minute')) / 60);
                day.querySelectorAll('.time-slot')[hour - 1].focus();
            }
            """);
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(scheduler.Locator(".time-slot:focus-visible")).ToHaveCountAsync(1);

        // Leaves the start of the event and of the focused slot behind the hour labels.
        await timedEvent.EvaluateAsync(
            """
            event => {
                const calendar = event.closest('.calendar');
                const gutter = calendar.querySelector('.time-grid .time-gutter');
                calendar.scrollLeft += event.getBoundingClientRect().left - gutter.getBoundingClientRect().left - 20;
            }
            """);

        var gutter = (await scheduler.Locator(".time-grid .time-gutter").BoundingBoxAsync())!;
        var eventBox = (await timedEvent.BoundingBoxAsync())!;
        var schedulerBox = (await scheduler.BoundingBoxAsync())!;
        eventBox.X.Should().BeInRange(gutter.X, gutter.X + gutter.Width - 1, "the event must start behind the hour labels");

        var clip = new Clip { X = schedulerBox.X, Y = eventBox.Y, Width = gutter.X + gutter.Width - schedulerBox.X, Height = eventBox.Height };
        var withCalendar = await page.ScreenshotAsync(new() { Clip = clip });
        await scheduler.Locator(".timed-days").EvaluateAsync("days => days.style.opacity = '0'");
        var withoutCalendar = await page.ScreenshotAsync(new() { Clip = clip });

        withCalendar.Should().Equal(withoutCalendar, "nothing in the calendar may show through the hour labels or beside them");
    }
}
