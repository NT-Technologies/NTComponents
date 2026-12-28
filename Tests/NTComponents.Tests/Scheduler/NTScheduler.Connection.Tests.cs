using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using NTComponents.Scheduler;
using NTComponents.Scheduler.Events;

namespace NTComponents.Tests.Scheduler;

/// <summary>
///     Covers what the scheduler renders before Blazor connects, and on a static page where it never does.
/// </summary>
public class NTScheduler_Connection_Tests : BunitContext {

    public NTScheduler_Connection_Tests() {
        var module = JSInterop.SetupModule(NTScheduler<NTEvent>.JsModulePathValue);
        module.SetupVoid("onLoad", _ => true).SetVoidResult();
        module.SetupVoid("onUpdate", _ => true).SetVoidResult();
        module.SetupVoid("onDispose", _ => true).SetVoidResult();
    }

    [Fact]
    public void While_Connecting_The_Toolbar_Is_Drawn_But_Inert() {
        var cut = RenderScheduler(interactive: false, RenderMode.InteractiveServer);

        cut.Find(".toolbar").HasAttribute("inert").Should().BeTrue();
        cut.FindAll(".toolbar button").Should().NotBeEmpty().And.OnlyContain(button => !button.HasAttribute("disabled"));
        cut.Find("section").GetAttribute("data-nt-connecting").Should().Be("true");
    }

    [Theory]
    [InlineData(NTSchedulerView.Month)]
    [InlineData(NTSchedulerView.Week)]
    [InlineData(NTSchedulerView.Day)]
    public void While_Connecting_The_Calendar_Is_Readable_But_Not_Operable(NTSchedulerView view) {
        var cut = RenderScheduler(interactive: false, RenderMode.InteractiveAuto, view);

        cut.FindAll(".event").Should().NotBeEmpty().And.OnlyContain(@event => @event.TextContent.Contains("Appointment") && !@event.ClassList.Contains("event-draggable") && !@event.ClassList.Contains("nt-ripple"));
        cut.FindAll("[tabindex]:not(.toolbar *), [role='button'], [role='option'], [role='listbox'], .resize-handle").Should().BeEmpty();
        cut.FindAll("[inert] .event, .event[inert]").Should().BeEmpty();
        cut.Find("section").GetAttribute("data-nt-scheduler-drag-enabled").Should().Be("false");
        cut.Find("section").GetAttribute("data-nt-scheduler-range-select-enabled").Should().Be("false");
        cut.Find("section").GetAttribute("data-nt-scheduler-slot-click-enabled").Should().Be("false");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Until_Connected_Hidden_Events_Are_Counted_In_Plain_Text(bool isStatic) {
        var cut = RenderScheduler(interactive: false, isStatic ? null : RenderMode.InteractiveServer);

        var more = cut.Find(".more-events");
        more.LocalName.Should().Be("span");
        more.TextContent.Should().Be("+2 more");
    }

    [Fact]
    public void On_A_Static_Page_The_Toolbar_Shows_Only_The_Title() {
        var cut = RenderScheduler(interactive: false, renderMode: null);

        cut.Find(".toolbar").TextContent.Trim().Should().Be("June 2024");
        cut.FindAll("button, input, [tabindex]").Should().BeEmpty();
        cut.Find("section").HasAttribute("data-nt-connecting").Should().BeFalse();
    }

    [Fact]
    public void On_A_Static_Page_Hidden_Date_Controls_Stay_Hidden() {
        var cut = RenderScheduler(interactive: false, renderMode: null, configure: parameters => parameters.Add(p => p.HideDateControls, true));

        cut.FindAll(".toolbar").Should().BeEmpty();
    }

    [Fact]
    public void Once_Connected_Every_Control_Works() {
        var cut = RenderScheduler(interactive: true, RenderMode.InteractiveServer);

        cut.Find("section").HasAttribute("data-nt-connecting").Should().BeFalse();
        cut.Find(".toolbar").HasAttribute("inert").Should().BeFalse();
        cut.FindAll(".event").Should().OnlyContain(@event => @event.GetAttribute("role") == "button" && @event.ClassList.Contains("event-draggable"));
        cut.FindAll(".month-day").Should().OnlyContain(day => day.GetAttribute("role") == "button");

        cut.Find("button.more-events").Click();

        cut.Find("section").ClassList.Should().Contain("nt-scheduler-view-day");
    }

    private IRenderedComponent<NTScheduler<NTEvent>> RenderScheduler(bool interactive, IComponentRenderMode? renderMode, NTSchedulerView view = NTSchedulerView.Month, Action<ComponentParameterCollectionBuilder<NTScheduler<NTEvent>>>? configure = null) {
        SetRendererInfo(new RendererInfo(interactive ? "Server" : "Static", interactive));
        return Render<NTScheduler<NTEvent>>(parameters => {
            if (renderMode is not null) {
                parameters.SetAssignedRenderMode(renderMode);
            }

            parameters
                .Add(p => p.Events, [.. Enumerable.Range(0, 6).Select(i => new NTEvent { Title = $"Appointment {i + 1}", EventStart = At(8 + i), EventEnd = At(9 + i) })])
                .Add(p => p.Date, At(12))
                .Add(p => p.TimeZone, TimeZoneInfo.Utc)
                .Add(p => p.View, view)
                .Add(p => p.EventClicked, _ => { })
                .Add(p => p.SlotClicked, _ => { })
                .Add(p => p.SlotSelected, _ => { });
            configure?.Invoke(parameters);
        });
    }

    private static DateTimeOffset At(int hour) => new(2024, 6, 12, hour, 0, 0, TimeSpan.Zero);
}
