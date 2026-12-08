using Microsoft.Playwright;

namespace NTComponents.IntegrationTests.Toast;

/// <summary>
///     Browser-level coverage for toasts and snackbars queued from static SSR while their hosts move from prerendered markup to an interactive render.
/// </summary>
[Collection(PlaywrightE2ECollection.Name)]
public class NotificationSsrHandoff_IntegrationTests : IAsyncLifetime {
    private PlaywrightFixture? _fixture;
    private IPage? _page;
    private string _appBaseUrl = default!;

    public async ValueTask InitializeAsync() {
        _fixture = new PlaywrightFixture();
        await _fixture.InitializeAsync();
        _page = _fixture.Page;
        _appBaseUrl = _fixture.ServerAddress;
    }

    public async ValueTask DisposeAsync() {
        if (_fixture is not null) {
            await _fixture.DisposeAsync();
        }
    }

    [Theory]
    [InlineData("server")]
    [InlineData("wasm")]
    public async Task HostBecomesInteractive_KeepsSsrQueuedNotificationsUntilDismissed(string mode) {
        ArgumentNullException.ThrowIfNull(_page);

        // Arrange: remember the prerendered hosts so the test can tell when the interactive render has replaced them.
        await _page.AddInitScriptAsync("""
            document.addEventListener('DOMContentLoaded', () => {
                window.__prerenderedNotificationHosts = [
                    document.querySelector('[data-nt-toast-host="true"]'),
                    document.querySelector('[data-nt-snackbar-host="true"]')
                ];
            });
            """);

        // Act
        await _page.GotoAsync($"{_appBaseUrl}/notification-ssr-handoff?mode={mode}", new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
        await _page.WaitForFunctionAsync(
            "() => window.__prerenderedNotificationHosts?.length === 2 && window.__prerenderedNotificationHosts.every(host => host && !host.isConnected)",
            null,
            new PageWaitForFunctionOptions { Timeout = 60000 });
        // The old page scripts are disposed one task after the interactive render replaces them.
        await _page.EvaluateAsync("() => new Promise(resolve => setTimeout(resolve, 100))");

        // Assert
        var toast = _page.GetByRole(AriaRole.Alert).Filter(new LocatorFilterOptions { HasText = "Queued during SSR" });
        var snackbar = _page.GetByRole(AriaRole.Status).Filter(new LocatorFilterOptions { HasText = "Snackbar queued during SSR" });
        (await toast.IsVisibleAsync()).Should().BeTrue();
        (await snackbar.IsVisibleAsync()).Should().BeTrue();

        await toast.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Dismiss notification" }).ClickAsync();
        await snackbar.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Dismiss notification" }).ClickAsync();
        await toast.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Detached });
        await snackbar.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Detached });
    }
}
