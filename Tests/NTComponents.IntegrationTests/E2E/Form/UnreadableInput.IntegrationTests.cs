using Microsoft.Playwright;

namespace NTComponents.IntegrationTests.Form;

/// <summary>
///     Types text the browser cannot read into number and date inputs. The browser reports such text as an empty value.
/// </summary>
[Collection(PlaywrightE2ECollection.Name)]
public class UnreadableInput_IntegrationTests : IAsyncLifetime {
    private const string NumberError = "field must be a number.";
    private const string DateError = "field must be a valid date.";

    private PlaywrightFixture? _fixture;
    private IPage _page = null!;

    public async ValueTask InitializeAsync() {
        _fixture = new PlaywrightFixture();
        await _fixture.InitializeAsync();
        _page = _fixture.Page;
    }

    public async ValueTask DisposeAsync() {
        if (_fixture is not null) {
            await _fixture.DisposeAsync();
        }
    }

    [Theory]
    [InlineData("server", "amount", "60-")]
    [InlineData("server", "empty-amount", "5e")]
    [InlineData("wasm", "amount", "60-")]
    [InlineData("wasm", "empty-amount", "5e")]
    public async Task Unreadable_Number_Keeps_Its_Text_And_Blocks_Submit(string mode, string field, string text) {
        await OpenAsync(mode);
        var input = Field(mode, field);

        await input.SelectTextAsync();
        await input.PressSequentiallyAsync(text);
        await ExpectNoErrorAsync(input);
        await _page.GetByTestId($"{mode}-save").ClickAsync();

        await ExpectErrorAsync(input, NumberError);
        await ExpectSubmitsAsync(mode, 0);
        (await HasBadInputAsync(input)).Should().BeTrue();

        // Correcting the text clears the error and lets the form submit.
        await input.PressAsync("End");
        await input.PressAsync("Backspace");
        await ExpectNoErrorAsync(input);
        await _page.GetByTestId($"{mode}-save").ClickAsync();

        await ExpectSubmitsAsync(mode, 1);
        await Assertions.Expect(input).ToHaveValueAsync(text[..^1]);
        await ExpectBoundAsync(mode, $"{field.Replace('-', ' ')} {text[..^1]}");
    }

    // Enter submits without leaving the field, and an empty field raises no change event.
    [Theory]
    [InlineData("server", "empty-amount", "5e", NumberError)]
    [InlineData("server", "empty-date", "01", DateError)]
    [InlineData("wasm", "empty-amount", "5e", NumberError)]
    [InlineData("wasm", "empty-date", "01", DateError)]
    public async Task Enter_Does_Not_Submit_Unreadable_Text_In_An_Empty_Field(string mode, string field, string text, string error) {
        await OpenAsync(mode);
        var input = Field(mode, field);

        await input.PressSequentiallyAsync(text);
        await input.PressAsync("Enter");

        await ExpectErrorAsync(input, error);
        await ExpectSubmitsAsync(mode, 0);
        (await HasBadInputAsync(input)).Should().BeTrue();
    }

    [Theory]
    [InlineData("server")]
    [InlineData("wasm")]
    public async Task Date_With_One_Part_Cleared_Keeps_Its_Text_And_Blocks_Submit(string mode) {
        await OpenAsync(mode);
        var input = Field(mode, "date");

        await input.PressAsync("Backspace");
        await ExpectBoundAsync(mode, ", date none");
        await ExpectNoErrorAsync(input);
        await _page.GetByTestId($"{mode}-save").ClickAsync();

        await ExpectErrorAsync(input, DateError);
        await ExpectSubmitsAsync(mode, 0);
        (await HasBadInputAsync(input)).Should().BeTrue();

        await input.PressSequentiallyAsync("01152027");
        await _page.GetByTestId($"{mode}-save").ClickAsync();

        await ExpectSubmitsAsync(mode, 1);
        await ExpectNoErrorAsync(input);
        await ExpectBoundAsync(mode, ", date 2027-01-15");
    }

    [Theory]
    [InlineData("server")]
    [InlineData("wasm")]
    public async Task Cleared_Fields_Bind_Null_And_Submit(string mode) {
        await OpenAsync(mode);

        await Field(mode, "amount").ClearAsync();
        await Field(mode, "date").ClearAsync();
        await _page.GetByTestId($"{mode}-save").ClickAsync();

        await ExpectSubmitsAsync(mode, 1);
        await ExpectBoundAsync(mode, "Amount none, empty amount none, live amount 7, date none");
    }

    [Theory]
    [InlineData("server")]
    [InlineData("wasm")]
    public async Task Negative_Number_Can_Be_Typed_Over_A_Value_Bound_While_Typing(string mode) {
        await OpenAsync(mode);
        var input = Field(mode, "live-amount");

        await input.SelectTextAsync();
        await input.PressSequentiallyAsync("-");
        await ExpectBoundAsync(mode, "live amount none");
        await ExpectNoErrorAsync(input);
        await input.PressSequentiallyAsync("5");

        await ExpectBoundAsync(mode, "live amount -5");
        await Assertions.Expect(input).ToHaveValueAsync("-5");
    }

    [Theory]
    [InlineData("server")]
    [InlineData("wasm")]
    public async Task Values_Set_By_The_Parent_Replace_Unreadable_Text_And_Clear_The_Errors(string mode) {
        await OpenAsync(mode);
        await Field(mode, "amount").SelectTextAsync();
        await Field(mode, "amount").PressSequentiallyAsync("60-");
        await Field(mode, "empty-amount").PressSequentiallyAsync("5e");
        await Field(mode, "date").PressAsync("Backspace");
        await _page.GetByTestId($"{mode}-save").ClickAsync();
        await ExpectErrorAsync(Field(mode, "date"), DateError);

        await _page.GetByTestId($"{mode}-replace").ClickAsync();

        await Assertions.Expect(Field(mode, "amount")).ToHaveValueAsync("60");
        await Assertions.Expect(Field(mode, "empty-amount")).ToHaveValueAsync("5");
        await Assertions.Expect(Field(mode, "date")).ToHaveValueAsync("2026-06-20");
        await _page.GetByTestId($"{mode}-save").ClickAsync();
        await ExpectSubmitsAsync(mode, 1);
    }

    // The browser checks a static form itself, but .NET 11 turns that check off.
    [Theory]
    [InlineData("static-amount", "5e", "Saved amount 5, seats 2, date none")]
    [InlineData("static-seats", "5e", "Saved amount none, seats 5, date none")]
    [InlineData("static-date", "01", "Saved amount none, seats 2, date 2027-01-15")]
    public async Task Static_Form_Does_Not_Post_Unreadable_Text(string field, string text, string saved) {
        await _page.GotoAsync($"{_fixture!.ServerAddress}/unreadable-input-static", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        var input = _page.Locator($"#{field}");
        var result = _page.GetByTestId("static-result");
        var posts = 0;
        _page.Request += (_, request) => posts += request.Method == "POST" ? 1 : 0;

        if (field == "static-seats") {
            await input.SelectTextAsync();
        }

        await input.PressSequentiallyAsync(text);
        await input.PressAsync("Enter");

        (await HasBadInputAsync(input)).Should().BeTrue();
        await Assertions.Expect(input).ToBeFocusedAsync();
        (await input.EvaluateAsync<bool>("element => element.validity.customError")).Should().BeFalse("the browser's message must show");
        await Assertions.Expect(result).ToHaveTextAsync("Not saved");
        posts.Should().Be(0);

        // Finish the date, or remove the "e".
        if (field == "static-date") {
            await input.PressSequentiallyAsync("152027");
        }
        else {
            await input.PressAsync("Backspace");
        }

        await input.PressAsync("Enter");

        await Assertions.Expect(result).ToHaveTextAsync(saved);
    }

    [Fact]
    public async Task Static_Form_Posts_Really_Empty_Fields_As_Null() {
        await _page.GotoAsync($"{_fixture!.ServerAddress}/unreadable-input-static", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });

        await _page.Locator("#static-amount").PressAsync("Enter");

        await Assertions.Expect(_page.GetByTestId("static-result")).ToHaveTextAsync("Saved amount none, seats 2, date none");
    }

    private static Task<bool> HasBadInputAsync(ILocator input) => input.EvaluateAsync<bool>("element => element.validity.badInput");

    private static async Task ExpectErrorAsync(ILocator input, string error) {
        await Assertions.Expect(input).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(input.Locator("xpath=ancestor::div[contains(concat(' ', @class, ' '), ' nt-input ')][1]").Locator(".nt-input-error-text")).ToContainTextAsync(error);
    }

    private static Task ExpectNoErrorAsync(ILocator input) => Assertions.Expect(input).ToHaveAttributeAsync("aria-invalid", "false");

    private Task ExpectBoundAsync(string mode, string text) => Assertions.Expect(_page.GetByTestId($"{mode}-bound")).ToContainTextAsync(text, new LocatorAssertionsToContainTextOptions { IgnoreCase = true });

    private Task ExpectSubmitsAsync(string mode, int count) => Assertions.Expect(_page.GetByTestId($"{mode}-submits")).ToHaveTextAsync($"Valid submits: {count}");

    private ILocator Field(string mode, string field) => _page.Locator($"#{mode}-{field}");

    private async Task OpenAsync(string mode) {
        await _page.GotoAsync($"{_fixture!.ServerAddress}/unreadable-input", new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
        await Assertions.Expect(_page.GetByTestId($"{mode}-runtime")).ToContainTextAsync("interactive", new LocatorAssertionsToContainTextOptions { Timeout = 30000 });
    }
}
