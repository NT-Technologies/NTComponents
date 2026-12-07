using Microsoft.Playwright;

namespace NTComponents.IntegrationTests;

/// <summary>
///     Base fixture for E2E tests using Playwright. Handles browser, context, and page lifecycle management with a test server using WebApplicationFactory.
/// </summary>
/// <param name="_contextOptions">Options for the browser context, such as touch emulation; the browser defaults apply when omitted.</param>
public class PlaywrightFixture(BrowserNewContextOptions? _contextOptions = null) : IAsyncLifetime {
    private static readonly Lazy<Task<SharedPlaywrightResources>> SharedResources = new(CreateSharedResourcesAsync);

    public HttpClient HttpClient => new() { BaseAddress = new Uri(ServerAddress) };
    public string ServerAddress => _resources?.Factory.ServerAddress ?? throw new InvalidOperationException("Web application factory is not initialized.");
    public IBrowserContext Context { get; private set; } = null!;
    public IPage Page { get; private set; } = null!;
    private SharedPlaywrightResources? _resources;

    static PlaywrightFixture() {
        AppDomain.CurrentDomain.ProcessExit += (_, _) => DisposeSharedResources();
    }

    /// <summary>
    ///     Clean up browser and application resources after test.
    /// </summary>
    public async ValueTask DisposeAsync() {
        if (Page != null) {
            await Page.CloseAsync();
        }

        if (Context != null) {
            await Context.CloseAsync();
        }

        _resources = null;
    }

    /// <summary>
    ///     Initialize the test application server and Playwright browser.
    /// </summary>
    public async ValueTask InitializeAsync() {
        _resources = await SharedResources.Value;
        Context = await _resources.Browser.NewContextAsync(_contextOptions);
        // The test host has no dotnet-watch provider for the SDK's Debug-build initializer.
        await Context.RouteAsync("**/_framework/dotnet-browser-tools/hot-reload-settings.json", route => route.FulfillAsync(new() { ContentType = "application/json", Body = "{\"hotReload\":false}" }));
        await StubGoogleFontsAsync(Context);
        Page = await Context.NewPageAsync();
    }

    /// <summary>
    ///     Answers Google Fonts stylesheet requests with an empty stylesheet so pages lay out with fallback fonts.
    /// </summary>
    /// <remarks>
    ///     Real fonts arrive from the internet whenever the network allows: a late Roboto swap rewraps text after a test has measured it,
    ///     and a slow download holds off <see cref="LoadState.NetworkIdle" />. The page still requests the stylesheets, so tests can
    ///     assert on those requests and links.
    /// </remarks>
    public static Task StubGoogleFontsAsync(IBrowserContext context) => context.RouteAsync("https://fonts.googleapis.com/**", route => route.FulfillAsync(new() { ContentType = "text/css", Body = string.Empty }));

    private static async Task<SharedPlaywrightResources> CreateSharedResourcesAsync() {
        var factory = new NTWebAppFactory();
        _ = factory.Services;

        var playwright = await Playwright.CreateAsync();
        var browserType = Environment.GetEnvironmentVariable("NTCOMPONENTS_TEST_BROWSER")?.ToLowerInvariant() switch {
            null or "" or "chromium" => playwright.Chromium,
            "firefox" => playwright.Firefox,
            "webkit" => playwright.Webkit,
            var name => throw new InvalidOperationException($"Unsupported test browser '{name}'. Use chromium, firefox, or webkit.")
        };
        var browser = await browserType.LaunchAsync(new() {
            Headless = true,
        });

        return new(factory, playwright, browser);
    }

    private static void DisposeSharedResources() {
        if (!SharedResources.IsValueCreated || !SharedResources.Value.IsCompletedSuccessfully) {
            return;
        }

        var resources = SharedResources.Value.Result;
        resources.Browser.CloseAsync().GetAwaiter().GetResult();
        resources.Playwright.Dispose();
        resources.Factory.Dispose();
    }

    private sealed record SharedPlaywrightResources(NTWebAppFactory Factory, IPlaywright Playwright, IBrowser Browser);
}
