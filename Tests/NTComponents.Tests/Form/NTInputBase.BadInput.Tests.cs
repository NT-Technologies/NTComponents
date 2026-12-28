using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using System.ComponentModel.DataAnnotations;

namespace NTComponents.Tests.Form;

public class NTInputBase_BadInput_Tests : BunitContext {
    private readonly TestModel _model = new();
    private readonly EditContext _editContext;

    public NTInputBase_BadInput_Tests() => _editContext = new EditContext(_model);

    [Fact]
    public void Unreadable_Number_Blocks_Validation_And_Shows_The_Error() {
        var cut = RenderNumber();

        ReportBadInput(cut, true);
        cut.Find("input").Change(string.Empty);

        Validate().Should().BeFalse();
        cut.Find(".nt-input-error-text").TextContent.Trim().Should().Be("The Count field must be a number.");
        cut.Find("input").GetAttribute("aria-invalid").Should().Be("true");
    }

    [Fact]
    public void Unreadable_Date_Blocks_Validation_And_Shows_The_Error() {
        var cut = RenderDate();

        ReportBadInput(cut, true);

        Validate().Should().BeFalse();
        cut.Find(".nt-input-error-text").TextContent.Trim().Should().Be("The Date field must be a valid date.");
    }

    [Fact]
    public void Error_Waits_For_Blur() {
        var cut = RenderNumber();

        ReportBadInput(cut, true);
        _editContext.GetValidationMessages().Should().BeEmpty();

        cut.Find("input").Blur();
        _editContext.GetValidationMessages().Should().Equal("The Count field must be a number.");
    }

    [Fact]
    public void Reporting_Unreadable_Text_Does_Not_Render() {
        var cut = RenderNumber();
        var renders = cut.RenderCount;

        ReportBadInput(cut, true);

        cut.RenderCount.Should().Be(renders);
    }

    [Fact]
    public void Readable_Text_Clears_The_Error() {
        var cut = RenderNumber();
        ReportBadInput(cut, true);
        Validate().Should().BeFalse();

        ReportBadInput(cut, false);

        cut.FindAll(".nt-input-error-text:not([hidden])").Should().BeEmpty();
        Validate().Should().BeTrue();
    }

    [Fact]
    public void Really_Empty_Number_Binds_Null_And_Is_Valid() {
        var cut = RenderNumber();

        cut.Find("input").Change(string.Empty);

        _model.Count.Should().BeNull();
        Validate().Should().BeTrue();
    }

    [Fact]
    public void Unreadable_Error_Shows_Ahead_Of_The_Required_Error() {
        _editContext.EnableDataAnnotationsValidation(Services);
        var cut = RenderWithEditContext<NTInputNumeric<int>>(parameters => parameters
            .Add(p => p.Value, _model.Required)
            .Add(p => p.ValueExpression, () => _model.Required));
        Validate().Should().BeFalse();

        ReportBadInput(cut, true);
        Validate().Should().BeFalse();

        cut.Find(".nt-input-error-text").TextContent.Trim().Should().Be("The Required field must be a number.");
    }

    // NTForm renders the field with the parent's old value once before the empty value arrives. Writing it would erase the text.
    [Fact]
    public void Old_Parent_Value_Is_Not_Rendered_Over_Unreadable_Text() {
        var cut = RenderNumber();
        ReportBadInput(cut, true);
        cut.Find("input").Change(string.Empty);

        SetValue(cut, 60);
        cut.Find("input").GetAttribute("value").Should().BeEmpty();
        Validate().Should().BeFalse();

        SetValue(cut, null);
        cut.Find("input").GetAttribute("value").Should().BeEmpty();
        Validate().Should().BeFalse();
    }

    [Fact]
    public void Resetting_To_The_Original_Value_Replaces_Unreadable_Text_And_Clears_The_Error() {
        var cut = RenderNumber();
        ReportBadInput(cut, true);
        cut.Find("input").Change(string.Empty);
        SetValue(cut, null);
        Validate().Should().BeFalse();

        SetValue(cut, 60);

        cut.Find("input").GetAttribute("value").Should().Be("60");
        Validate().Should().BeTrue();
    }

    [Theory]
    [InlineData(5)]
    [InlineData(null)]
    public void Parent_Value_Replacing_Text_That_Was_Never_Bound_Clears_The_Error(int? replacement) {
        var cut = RenderNumber();
        ReportBadInput(cut, true);
        Validate().Should().BeFalse();

        SetValue(cut, replacement);

        cut.Find("input").GetAttribute("value").Should().Be(replacement?.ToString() ?? string.Empty);
        Validate().Should().BeTrue();
    }

    [Fact]
    public void Date_The_Parent_Keeps_Replaces_Half_Typed_Text_On_Blur() {
        var cut = RenderWithEditContext<NTInputDateTime<DateOnly?>>(parameters => parameters
            .Add(p => p.Value, _model.Date)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<DateOnly?>(this, _ => { }))
            .Add(p => p.ValueExpression, () => _model.Date));
        cut.Find("input").Focus();
        ReportBadInput(cut, true);
        cut.Find("input").Change(string.Empty);
        cut.FindComponent<NTInputDateTime<DateOnly?>>().Render(parameters => parameters.Add(p => p.Value, _model.Date));

        cut.Find("input").Blur();

        cut.Find("input").GetAttribute("value").Should().Be("2026-06-20");
        Validate().Should().BeTrue();
    }

    [Fact]
    public void Error_Shows_While_Focused_After_A_Valid_Date_Was_Typed() {
        var cut = RenderDate();
        cut.Find("input").Focus();
        cut.Find("input").Change("2027-01-15");
        ReportBadInput(cut, true);
        cut.Find("input").Change(string.Empty);

        Validate().Should().BeFalse();

        cut.Find("input").GetAttribute("aria-invalid").Should().Be("true");
    }

    [Fact]
    public async Task Removed_Field_No_Longer_Blocks_The_Form() {
        var cut = RenderNumber();
        ReportBadInput(cut, true);
        Validate().Should().BeFalse();
        var messagesAtLastNotification = -1;
        _editContext.OnValidationStateChanged += (_, _) => messagesAtLastNotification = _editContext.GetValidationMessages().Count();

        await DisposeComponentsAsync();

        messagesAtLastNotification.Should().Be(0, "a validation summary must drop the message");
        Validate().Should().BeTrue();
    }

    [Fact]
    public void Disabled_Field_Does_Not_Block_The_Form_Until_It_Is_Enabled_Again() {
        var cut = RenderNumber();
        ReportBadInput(cut, true);
        Validate().Should().BeFalse();

        SetDisabled(cut, true);
        _editContext.GetValidationMessages().Should().BeEmpty();
        Validate().Should().BeTrue();

        SetDisabled(cut, false);
        Validate().Should().BeFalse();
    }

    [Theory]
    [InlineData("image-width")]
    [InlineData("image-height")]
    public void Image_Size_Draft_In_The_Editor_Does_Not_Block_The_Form(string role) {
        Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var cut = RenderWithEditContext<EditorToolImagePanel>(_ => { });
        var input = cut.Find($"[data-role='{role}']");

        input.TriggerEvent("onntbadinput", EventArgs.Empty);
        cut.Find($"[data-role='{role}']").Blur();

        Validate().Should().BeTrue();
    }

    [Fact]
    public void Field_Without_A_Form_Accepts_The_Report() {
        int? value = 60;
        var cut = Render<NTInputNumeric<int>>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<int?>(this, newValue => value = newValue))
            .Add(p => p.ValueExpression, () => value));

        cut.Find("input").TriggerEvent("onntbadinput", EventArgs.Empty);
        cut.Find("input").Change(string.Empty);
        cut.Find("input").Blur();

        value.Should().BeNull();
        cut.Find("input").GetAttribute("value").Should().BeEmpty();
    }

    private bool Validate() => Renderer.Dispatcher.InvokeAsync(_editContext.Validate).GetAwaiter().GetResult();

    private static void ReportBadInput(IRenderedComponent<CascadingValue<EditContext>> cut, bool badInput) => cut.Find("input").TriggerEvent(badInput ? "onntbadinput" : "onntreadableinput", EventArgs.Empty);

    private static void SetDisabled(IRenderedComponent<CascadingValue<EditContext>> cut, bool disabled) => cut.FindComponent<NTInputNumeric<int>>().Render(parameters => parameters.Add(p => p.Disabled, disabled));

    private static void SetValue(IRenderedComponent<CascadingValue<EditContext>> cut, int? value) => cut.FindComponent<NTInputNumeric<int>>().Render(parameters => parameters.Add(p => p.Value, value));

    private IRenderedComponent<CascadingValue<EditContext>> RenderNumber() => RenderWithEditContext<NTInputNumeric<int>>(parameters => parameters
        .Add(p => p.Value, _model.Count)
        .Add(p => p.ValueChanged, EventCallback.Factory.Create<int?>(this, value => _model.Count = value))
        .Add(p => p.ValueExpression, () => _model.Count));

    private IRenderedComponent<CascadingValue<EditContext>> RenderDate() => RenderWithEditContext<NTInputDateTime<DateOnly?>>(parameters => parameters
        .Add(p => p.Value, _model.Date)
        .Add(p => p.ValueChanged, EventCallback.Factory.Create<DateOnly?>(this, value => _model.Date = value))
        .Add(p => p.ValueExpression, () => _model.Date));

    private IRenderedComponent<CascadingValue<EditContext>> RenderWithEditContext<TComponent>(Action<ComponentParameterCollectionBuilder<TComponent>> configure) where TComponent : IComponent => Render<CascadingValue<EditContext>>(parameters => parameters
        .Add(p => p.Value, _editContext)
        .AddChildContent(configure));

    private sealed class TestModel {
        public int? Count { get; set; } = 60;

        public DateOnly? Date { get; set; } = new(2026, 6, 20);

        [Required]
        public int? Required { get; set; }
    }
}
