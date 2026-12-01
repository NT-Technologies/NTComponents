#if NET11_0_OR_GREATER
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace NTComponents.IntegrationTests.Form;

// .NET 11 validates static SSR forms in the browser and blocks the post, so NT inputs must show its messages themselves.
[Collection(PlaywrightE2ECollection.Name)]
public class StaticClientValidation_IntegrationTests : IAsyncLifetime {
    private readonly PlaywrightFixture _fixture = new();

    public ValueTask InitializeAsync() => _fixture.InitializeAsync();
    public ValueTask DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task EmptySubmit_ShowsMessagesWithoutPosting() {
        var page = await OpenAsync();
        // The always-rendered error slot must not add a supporting row's spacing to a field that shows nothing below it.
        var nameRow = page.Locator(".nt-input").Filter(new() { Has = Textbox(page, "Name") }).Locator(".nt-input-supporting-row");
        await Expect(nameRow).ToBeHiddenAsync();

        await SubmitAsync(page, "Submit");
        await Expect(nameRow).ToBeVisibleAsync();

        await ExpectFieldErrorAsync(page, Textbox(page, "Name"), "Enter a name.");
        await ExpectFieldErrorAsync(page, Textbox(page, "Price"), "Enter a price.");
        await Expect(Textbox(page, "Name")).ToBeFocusedAsync();
        await Expect(page.GetByTestId("submit-status")).ToHaveTextAsync("Not submitted.");
        await Expect(page.GetByText("From $1 to $1,000")).ToBeHiddenAsync();
    }

    [Fact]
    public async Task Currency_ValidatesRawValueAndClearsWhenFixed() {
        var page = await OpenAsync();
        var price = Textbox(page, "Price");
        await SubmitAsync(page, "Submit");

        await price.FillAsync("5000");
        await ExpectFieldErrorAsync(page, price, "Enter a price from 1 to 1,000.");

        await price.FillAsync("250");
        await Expect(price).ToHaveAttributeAsync("aria-invalid", "false");
        await Expect(page.GetByText("From $1 to $1,000")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task ValidSubmit_PostsRawCurrencyValue() {
        var page = await OpenAsync();

        await Textbox(page, "Name").FillAsync("Widget");
        await Textbox(page, "Price").FillAsync("250.5");
        await SubmitAsync(page, "Submit");

        await Expect(page.GetByTestId("submit-status")).ToHaveTextAsync("Submitted Widget at 250.5.");
    }

    [Fact]
    public async Task EmptyChoicesSubmit_ShowsEveryFieldMessage() {
        var page = await OpenAsync();

        await SubmitAsync(page, "Submit choices");

        await ExpectFieldErrorAsync(page, page.GetByRole(AriaRole.Combobox, new() { Name = "Category", Exact = true }), "Choose a category.");
        await ExpectFieldErrorAsync(page, page.GetByRole(AriaRole.Radio, new() { Name = "Small", Exact = true }), "Choose a size.");
        await ExpectFieldErrorAsync(page, page.GetByRole(AriaRole.Combobox, new() { Name = "Roles", Exact = true }), "Choose at least one role.");
        await ExpectFieldErrorAsync(page, Textbox(page, "Notes"), "Enter notes.");
        await Expect(page.GetByTestId("choices-status")).ToHaveTextAsync("Not submitted.");
    }

    // The combobox starts with a value because it cannot be edited under static SSR; the editor is prefilled alongside it.
    [Fact]
    public async Task FixedChoices_ClearMessagesAndPostEveryRole() {
        var page = await OpenAsync("?prefill=true");
        await SubmitAsync(page, "Submit choices");
        await Expect(page.GetByText("Choose a category.")).ToBeVisibleAsync();
        await Expect(page.GetByText("Choose at least one role.")).ToBeHiddenAsync();
        await Expect(page.GetByText("Enter notes.")).ToBeHiddenAsync();

        await page.GetByRole(AriaRole.Combobox, new() { Name = "Category", Exact = true }).SelectOptionAsync("tools");
        await page.GetByRole(AriaRole.Radio, new() { Name = "Small", Exact = true }).CheckAsync();
        await Expect(page.GetByText("Choose a category.")).ToBeHiddenAsync();
        await Expect(page.GetByText("Choose a size.")).ToBeHiddenAsync();

        await SubmitAsync(page, "Submit choices");
        await Expect(page.GetByTestId("choices-status")).ToHaveTextAsync("Submitted tools, small, admin+editor.");
    }

    // .NET 11 builds a form's client rules before nested InputBase components (the range's start and end) register, so the
    // form posts and the server renders the message, as on .NET 10.
    [Fact]
    public async Task EmptyDatesSubmit_FallsBackToServerValidation() {
        var page = await OpenAsync();

        await SubmitAsync(page, "Submit dates");

        await Expect(page.GetByRole(AriaRole.Alert).Filter(new() { HasText = "Choose a start date." })).ToBeVisibleAsync();
    }

    private async Task<IPage> OpenAsync(string query = "") {
        var page = _fixture.Page;
        await page.GotoAsync($"{_fixture.ServerAddress}/static-client-validation{query}");
        // The validator registers fields when Blazor starts, so submitting earlier would post without client validation.
        await page.WaitForFunctionAsync("() => !!window.Blazor?.formValidation && !!customElements.get('nt-form-value')");
        // The combobox and rich text editor scripts load after Blazor starts.
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        return page;
    }

    private static ILocator Textbox(IPage page, string name) => page.GetByRole(AriaRole.Textbox, new() { Name = name, Exact = true });

    private static Task SubmitAsync(IPage page, string label) => page.GetByRole(AriaRole.Button, new() { Name = label, Exact = true }).ClickAsync();

    private static async Task ExpectFieldErrorAsync(IPage page, ILocator control, string message) {
        var error = page.GetByRole(AriaRole.Alert).Filter(new() { HasText = message });

        await Expect(error).ToBeVisibleAsync();
        await Expect(control).ToHaveAttributeAsync("aria-invalid", "true");
        var errorId = await error.GetAttributeAsync("id");
        await Expect(control).ToHaveAttributeAsync("aria-describedby", new Regex($@"(^|\s){Regex.Escape(errorId!)}(\s|$)"));
    }
}
#endif
