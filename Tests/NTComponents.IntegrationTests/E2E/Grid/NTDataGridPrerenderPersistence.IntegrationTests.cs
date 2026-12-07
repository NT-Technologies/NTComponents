using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace NTComponents.IntegrationTests.Grid;

[Collection(PlaywrightE2ECollection.Name)]
public class NTDataGridPrerenderPersistence_IntegrationTests : IAsyncLifetime {
    private readonly PlaywrightFixture _fixture = new();

    public ValueTask InitializeAsync() => _fixture.InitializeAsync();
    public ValueTask DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task PersistenceEnabled_PrerenderCompletesAndHydrationReusesProviderResult() {
        var response = await OpenAsync(string.Empty);
        response.Should().NotBeNull();
        response!.Status.Should().Be(200);
        var html = await response.TextAsync();
        html.Should().Contain("Fetch 1");
        html.Should().NotContain("InvalidOperationException");

        await _fixture.Page.GetByRole(AriaRole.Button, new() { Name = "Show fetch count" }).ClickAsync();
        await Expect(_fixture.Page.GetByLabel("Provider fetch count")).ToHaveTextAsync("1");
        await Expect(_fixture.Page.GetByRole(AriaRole.Cell, new() { Name = "Fetch 1" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task PersistenceDisabled_HydrationFetchesAgain() {
        await OpenAsync("&optOut=true");
        await _fixture.Page.GetByRole(AriaRole.Button, new() { Name = "Show fetch count" }).ClickAsync();
        await Expect(_fixture.Page.GetByLabel("Provider fetch count")).ToHaveTextAsync("2");
        await Expect(_fixture.Page.GetByRole(AriaRole.Cell, new() { Name = "Fetch 2" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task DistinctPersistenceKeys_RestoreBothGridsWithoutDuplicateFetches() {
        var response = await OpenAsync("&two=true");
        response.Should().NotBeNull();
        response!.Status.Should().Be(200);
        (await response.TextAsync()).Should().Contain("Prerender persistence grid");
        await Expect(_fixture.Page.GetByRole(AriaRole.Table, new() { Name = "Prerender persistence grid" })).ToHaveCountAsync(2);

        await _fixture.Page.GetByRole(AriaRole.Button, new() { Name = "Show fetch count" }).ClickAsync();
        await Expect(_fixture.Page.GetByLabel("Provider fetch count")).ToHaveTextAsync("2");
    }

    [Fact]
    public async Task RestoredProviderResult_ExplicitRefreshFetchesAgain() {
        await OpenAsync(string.Empty);
        await Expect(_fixture.Page.GetByRole(AriaRole.Cell, new() { Name = "Fetch 1" })).ToBeVisibleAsync();

        await _fixture.Page.GetByRole(AriaRole.Button, new() { Name = "Refresh grid" }).ClickAsync();
        await Expect(_fixture.Page.GetByRole(AriaRole.Cell, new() { Name = "Fetch 2" })).ToBeVisibleAsync();
        await _fixture.Page.GetByRole(AriaRole.Button, new() { Name = "Show fetch count" }).ClickAsync();
        await Expect(_fixture.Page.GetByLabel("Provider fetch count")).ToHaveTextAsync("2");
    }

    private async Task<IResponse?> OpenAsync(string query) {
        var response = await _fixture.Page.GotoAsync($"{_fixture.ServerAddress}/grid-prerender-persistence?id={Guid.NewGuid():N}{query}");
        // Prerendered buttons ignore clicks until the circuit renders the page.
        await _fixture.Page.Locator("output[data-interactive]").WaitForAsync();
        return response;
    }
}
