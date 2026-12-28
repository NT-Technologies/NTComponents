using Microsoft.Playwright;
using System.Globalization;

namespace NTComponents.IntegrationTests.Form;

[Collection(PlaywrightE2ECollection.Name)]
public class NTInputDateTime_IntegrationTests : IAsyncLifetime {

    private PlaywrightFixture? _fixture;
    private IPage? _page;

    public async ValueTask InitializeAsync() {
        _fixture = new PlaywrightFixture();
        await _fixture.InitializeAsync();
        _page = _fixture.Page;
    }

    public async ValueTask DisposeAsync() {
        if (_fixture != null) {
            await _fixture.DisposeAsync();
        }
    }

    [Fact]
    public async Task Native_Date_Preserves_Segmented_Year_Entry_Inside_NTForm() {
        ArgumentNullException.ThrowIfNull(_fixture);
        ArgumentNullException.ThrowIfNull(_page);

        await _page.GotoAsync($"{_fixture.ServerAddress}/date-time-render-modes", new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });

        var runtime = _page.GetByTestId("intersect-restriction-runtime");
        await Assertions.Expect(runtime).ToContainTextAsync("interactive", new LocatorAssertionsToContainTextOptions { Timeout = 15000 });

        var input = _page.Locator("#intersect-new-restriction-form").GetByLabel("Start Date");
        await input.PressSequentiallyAsync("01012000", new LocatorPressSequentiallyOptions { Delay = 25 });

        await Assertions.Expect(input).ToHaveValueAsync("2000-01-01");
        await Assertions.Expect(_page.GetByTestId("intersect-new-restriction-form-bound-start-date")).ToContainTextAsync("01/01/2000");

        await input.BlurAsync();

        await Assertions.Expect(input).ToHaveValueAsync("2000-01-01");
        var rootClass = await input.Locator("xpath=ancestor::div[contains(@class, 'nt-input-date-time')][1]").GetAttributeAsync("class");
        rootClass.Should().Contain("nt-modified");
        rootClass.Should().NotContain("nt-invalid");
    }

    [Theory]
    [InlineData("server")]
    [InlineData("wasm")]
    public async Task Native_Date_Typed_Over_An_Existing_Value_Inside_NTForm_Binds_The_Typed_Date(string mode) {
        var input = await OpenDateEditFormAsync(mode);
        var bound = _page!.GetByTestId($"{mode}-date-edit-bound");

        // January 1 also covers a day that starts with 0 and shares its first digit with the month.
        var dates = Enumerable.Range(1, 12).Select(month => new DateOnly(2027, month, 15)).Append(new DateOnly(2028, 1, 1));
        foreach (var date in dates) {
            await input.PressSequentiallyAsync(date.ToString("MMddyyyy", CultureInfo.InvariantCulture), new LocatorPressSequentiallyOptions { Delay = 60 });

            var expected = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            await Assertions.Expect(input).ToHaveValueAsync(expected);
            await Assertions.Expect(bound).ToHaveTextAsync($"Bound date: {expected}");

            await input.BlurAsync();

            await Assertions.Expect(input).ToHaveValueAsync(expected);
        }
    }

    [Theory]
    [InlineData("server")]
    [InlineData("wasm")]
    public async Task Native_Date_Typed_Without_Pauses_Keeps_The_Typed_Date_When_The_Parent_Saves_Asynchronously(string mode) {
        await OpenDateEditFormAsync(mode);
        var input = _page!.Locator($"#{mode}-date-edit-async");
        var bound = _page.GetByTestId($"{mode}-date-edit-async-bound");

        await input.PressSequentiallyAsync("11052027");
        await input.BlurAsync();

        // Outlast the overlapping saves so a late one cannot restore an earlier date after the assertions.
        await _page.WaitForTimeoutAsync(500);
        await Assertions.Expect(bound).ToHaveTextAsync("Asynchronously saved date: 2027-11-05");
        await Assertions.Expect(input).ToHaveValueAsync("2027-11-05");
    }

    [Theory]
    [InlineData("server")]
    [InlineData("wasm")]
    public async Task Clearing_A_Required_Native_Date_Binds_Null_And_Shows_The_Error_On_Enter(string mode) {
        var input = await OpenDateEditFormAsync(mode);

        await input.PressAsync("Delete");
        await Assertions.Expect(_page!.GetByTestId($"{mode}-date-edit-bound")).ToHaveTextAsync("Bound date: empty");

        await input.PressAsync("Enter");

        await Assertions.Expect(input).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(input).ToBeFocusedAsync();

        await input.BlurAsync();

        await Assertions.Expect(input).ToHaveValueAsync(string.Empty);
        await Assertions.Expect(input).ToHaveAttributeAsync("aria-invalid", "true");
    }

    [Fact]
    public async Task Native_Date_Markup_Remains_Available_In_Static_Ssr() {
        ArgumentNullException.ThrowIfNull(_fixture);

        using var response = await _fixture.HttpClient.GetAsync("/date-time-render-modes", TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.EnsureSuccessStatusCode();
        html.Should().Contain("SSR runtime: static");
        html.Should().Contain("id=\"ssr-native-date\"");
        html.Should().Contain("type=\"date\"");
        html.Should().Contain("format=\"MM/dd/yyyy\"");
        html.Should().Contain("data-nt-dtp-native-input=\"true\"");
    }

    [Fact]
    public async Task Invalid_Empty_Field_Prompts_Use_The_Error_Color() {
        ArgumentNullException.ThrowIfNull(_fixture);
        ArgumentNullException.ThrowIfNull(_page);

        await _page.GotoAsync($"{_fixture.ServerAddress}/validation-render-modes", new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });

        var form = _page.GetByTestId("server-form");
        await Assertions.Expect(_page.GetByTestId("server-runtime")).ToContainTextAsync("interactive", new LocatorAssertionsToContainTextOptions { Timeout = 15000 });
        await form.GetByRole(AriaRole.Button, new() { Name = "Submit" }).ClickAsync();

        var placeholderField = _page.GetByTestId("server-placeholder-field");
        var dateField = _page.GetByTestId("server-date-mask-field");
        var selectField = _page.GetByTestId("server-select-placeholder-field");
        await Assertions.Expect(placeholderField).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(dateField).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(selectField).ToHaveAttributeAsync("aria-invalid", "true");

        var placeholderColors = await placeholderField.EvaluateAsync<string[]>("""
            element => {
                const root = element.closest('.nt-input');
                const errorText = root?.querySelector('.nt-input-error-text');
                return [getComputedStyle(element, '::placeholder').color, errorText ? getComputedStyle(errorText).color : ''];
            }
            """);
        var dateMaskColors = await dateField.EvaluateAsync<string[]>("""
            element => {
                const root = element.closest('.nt-input');
                const errorText = root?.querySelector('.nt-input-error-text');
                return [
                    getComputedStyle(element, '::-webkit-datetime-edit').webkitTextFillColor,
                    errorText ? getComputedStyle(errorText).color : ''
                ];
            }
            """);
        var selectPlaceholderColors = await selectField.EvaluateAsync<string[]>("""
            element => {
                const root = element.closest('.nt-input');
                const errorText = root?.querySelector('.nt-input-error-text');
                return [getComputedStyle(element).webkitTextFillColor, errorText ? getComputedStyle(errorText).color : ''];
            }
            """);

        placeholderColors[0].Should().Be(placeholderColors[1]);
        dateMaskColors[0].Should().Be(dateMaskColors[1]);
        selectPlaceholderColors[0].Should().Be(selectPlaceholderColors[1]);
    }

    private async Task<ILocator> OpenDateEditFormAsync(string mode) {
        ArgumentNullException.ThrowIfNull(_fixture);
        ArgumentNullException.ThrowIfNull(_page);

        await _page.GotoAsync($"{_fixture.ServerAddress}/date-time-render-modes", new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
        await Assertions.Expect(_page.GetByTestId($"{mode}-date-edit-runtime")).ToContainTextAsync("interactive", new LocatorAssertionsToContainTextOptions { Timeout = 30000 });

        var input = _page.Locator($"#{mode}-date-edit");
        await Assertions.Expect(input).ToHaveValueAsync("2026-06-20");
        return input;
    }
}
