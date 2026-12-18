using Microsoft.Playwright;

namespace NTComponents.IntegrationTests.Carousel;

/// <summary>Opens and measures the center-aligned hero demos on the LiveTest /carousel page.</summary>
internal static class CarouselTestPage {
    internal const string LinksSection = "section[data-layout-example='center-hero-links']";

    // At the 1022px test viewport the hero's snap points are 623px apart. A release settles on the snap nearest the drag
    // plus its velocity, so a drag past halfway reaches the next item even when a slow runner coalesces the moves.
    internal const float DragToNextItem = -360;

    internal static async Task OpenAsync(IPage page, string baseUrl, string section) {
        await page.SetViewportSizeAsync(1_022, 900);
        await page.GotoAsync($"{baseUrl}/carousel", new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
        await page.WaitForFunctionAsync(
            """
            selector => {
                const carousel = document.querySelector(`${selector} nt-carousel`);
                return carousel?.dataset.enhanced === 'true' && typeof carousel?.dotNetRef?.invokeMethodAsync === 'function';
            }
            """,
            section,
            new PageWaitForFunctionOptions { Timeout = 10_000 });
        await page.Locator(section).EvaluateAsync("section => section.scrollIntoView({ block: 'center' })");
        await page.Mouse.MoveAsync(1_010, 20);
    }

    // The first item has no leading neighbor, so the tests center the second one with the keyboard and leave it unfocused.
    internal static async Task OpenWithSecondItemCenteredAsync(IPage page, string baseUrl, string section = LinksSection) {
        await OpenAsync(page, baseUrl, section);
        await page.Locator($"{section} [data-carousel-item]").First.FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await WaitForStatusAsync(page, section, "Settled item: 2");
        await page.EvaluateAsync("() => document.activeElement?.blur()");
    }

    // A point on the first link in item `index`, 40px inside the leading or trailing end of the part its mask draws. In the
    // center-aligned hero the next item's box overlaps the trailing half of the centered item.
    internal static async Task<(float X, float Y)> LinkPointAsync(IPage page, int index, bool trailing, string section = LinksSection) {
        var point = await page.Locator($"{section} [data-carousel-item]").Nth(index).EvaluateAsync<float[]>(
            """
            (item, trailing) => {
                const mask = item.querySelector('.nt-carousel-item-mask').getBoundingClientRect();
                const link = item.querySelector('a').getBoundingClientRect();
                const x = trailing ? Math.min(mask.right, link.right) - 40 : Math.max(mask.left, link.left) + 40;
                return [x, (link.top + link.bottom) / 2];
            }
            """,
            trailing);
        return (point[0], point[1]);
    }

    internal static async Task<(float X, float Y)> CenterOfAsync(IPage page, string selector) {
        var box = (await page.Locator(selector).BoundingBoxAsync())!;
        return (box.X + (box.Width / 2), box.Y + (box.Height / 2));
    }

    internal static async Task WaitForStatusAsync(IPage page, string section, string status) {
        try {
            await page.WaitForFunctionAsync(
                "([selector, status]) => document.querySelector(`${selector} output.status`)?.textContent.trim() === status",
                new[] { section, status },
                new PageWaitForFunctionOptions { Timeout = 5_000 });
        }
        catch (TimeoutException) {
            var actual = await page.Locator($"{section} output.status").TextContentAsync();
            var hash = await page.EvaluateAsync<string>("() => location.hash");
            throw new TimeoutException($"Expected status '{status}' but it stayed '{actual?.Trim()}' (hash '{hash}').");
        }
    }

    internal static async Task<string> WaitForStatusChangeAsync(IPage page, string section, string from) {
        await page.WaitForFunctionAsync(
            "([selector, status]) => document.querySelector(`${selector} output.status`)?.textContent.trim() !== status",
            new[] { section, from },
            new PageWaitForFunctionOptions { Timeout = 5_000 });
        return (await page.Locator($"{section} output.status").TextContentAsync())!.Trim();
    }

    // Waits briefly for the hash a click would set and returns the hash the page ends with.
    internal static async Task<string> WaitForHashAsync(IPage page, string hash) {
        try {
            await page.WaitForFunctionAsync("hash => location.hash === hash", hash, new PageWaitForFunctionOptions { Timeout = 1_500 });
        }
        catch (TimeoutException) {
            // The caller asserts on the hash the page actually has.
        }

        return await page.EvaluateAsync<string>("() => location.hash");
    }
}
