using System.Globalization;
using Microsoft.AspNetCore.Components.Web;
using NTComponents.Scheduler;
using NTComponents.Scheduler.Events;

namespace NTComponents.Tests.Scheduler;

public class NTScheduler_Keyboard_Tests : BunitContext {
    private const string SlotSelector = ".time-slot, .all-day-drop-zone, .month-day";

    public NTScheduler_Keyboard_Tests() {
        var module = JSInterop.SetupModule(NTScheduler<NTEvent>.JsModulePathValue);
        module.SetupVoid("onLoad", _ => true).SetVoidResult();
        module.SetupVoid("onUpdate", _ => true).SetVoidResult();
        module.SetupVoid("onDispose", _ => true).SetVoidResult();
    }

    [Theory]
    [InlineData(NTSchedulerView.Month, 42)]
    [InlineData(NTSchedulerView.Week, 175)]
    [InlineData(NTSchedulerView.Day, 25)]
    public void Slots_Are_Not_Focusable_Or_Announced_Without_Slot_Callbacks(NTSchedulerView view, int slotCount) {
        var cut = RenderScheduler(view, parameters => parameters.Add(p => p.AllowDraggingEvents, true));

        var slots = cut.FindAll(SlotSelector);
        slots.Should().HaveCount(slotCount);
        slots.Should().OnlyContain(slot => slot.LocalName == "div" && !slot.HasAttribute("tabindex") && !slot.HasAttribute("role"));
        cut.FindAll("[role='listbox']").Should().BeEmpty();
    }

    [Theory]
    [InlineData(NTSchedulerView.Month, ".month-day", 42)]
    [InlineData(NTSchedulerView.Week, ".all-day-drop-zone", 7)]
    [InlineData(NTSchedulerView.Week, ".time-slot", 168)]
    [InlineData(NTSchedulerView.Day, ".time-slot", 24)]
    public void Clickable_Slots_Have_Unique_Names_And_One_Tab_Stop(NTSchedulerView view, string selector, int slotCount) {
        var cut = RenderScheduler(view, parameters => parameters.Add(p => p.SlotClicked, _ => { }));

        var slots = cut.FindAll(selector);
        slots.Select(slot => slot.GetAttribute("aria-label")).Distinct().Should().HaveCount(slotCount).And.NotContainNulls();
        slots.Count(slot => slot.GetAttribute("tabindex") == "0").Should().Be(1);
        slots.Count(slot => slot.GetAttribute("tabindex") == "-1").Should().Be(slotCount - 1);
    }

    [Fact]
    public void Slot_Names_Include_Day_And_Time() {
        var cut = RenderScheduler(NTSchedulerView.Day, parameters => parameters.Add(p => p.SlotClicked, _ => { }));
        var day = FormatDate(12);

        cut.Find(".time-slot[data-nt-scheduler-drop-slot='840']").GetAttribute("aria-label").Should().Be($"{day}, {FormatTime(14)}");
        cut.Find(".all-day-drop-zone").GetAttribute("aria-label").Should().Be($"{day}, all day");
    }

    [Fact]
    public void Range_Selection_Alone_Enables_Only_Time_Slots() {
        var week = RenderScheduler(NTSchedulerView.Week, parameters => parameters.Add(p => p.SlotSelected, _ => { }));

        week.FindAll(".time-slot[tabindex]").Should().HaveCount(168);
        week.FindAll(".all-day-drop-zone[tabindex]").Should().BeEmpty();
        week.FindAll("[role='listbox'][aria-multiselectable='true']").Should().HaveCount(7);
        week.FindAll("[role='listbox'] > :not([role='option'])").Should().BeEmpty();

        var month = RenderScheduler(NTSchedulerView.Month, parameters => parameters.Add(p => p.SlotSelected, _ => { }));
        month.FindAll(".month-day[tabindex]").Should().BeEmpty();
    }

    [Theory]
    [InlineData(NTSchedulerView.Month, ".event-month")]
    [InlineData(NTSchedulerView.Week, ".event-timed")]
    [InlineData(NTSchedulerView.Week, ".all-day-grid .event")]
    public void Clickable_Events_Are_Focusable_Buttons(NTSchedulerView view, string selector) {
        NTEvent? clicked = null;
        var cut = RenderScheduler(view, parameters => parameters.Add(p => p.EventClicked, @event => clicked = @event));

        var element = cut.Find(selector);
        element.GetAttribute("role").Should().Be("button");
        element.GetAttribute("tabindex").Should().Be("0");
        element.Click(new MouseEventArgs());

        clicked.Should().NotBeNull();
        element.GetAttribute("aria-label").Should().StartWith(clicked!.Title);
    }

    [Fact]
    public void Events_Are_Not_Tab_Stops_Without_EventClicked() {
        var cut = RenderScheduler(NTSchedulerView.Week);

        cut.FindAll(".event").Should().NotBeEmpty().And.OnlyContain(element => element.LocalName == "article" && !element.HasAttribute("tabindex") && !element.HasAttribute("role"));
    }

    [Fact]
    public void Event_Names_Describe_When_They_Happen() {
        var cut = RenderScheduler(NTSchedulerView.Month, parameters => parameters.Add(p => p.EventClicked, _ => { }).Add(p => p.ShowDescription, true));
        cut.Render(parameters => parameters.Add(p => p.Events, new List<NTEvent> {
            new() { Title = "Review", Description = "Room 2", EventStart = At(12, 9), EventEnd = At(12, 10) },
            new() { Title = "Late shift", EventStart = At(12, 22), EventEnd = At(13, 0) },
            new() { Title = "Holiday", EventStart = At(12, 0), EventEnd = At(13, 0), IsAllDay = true },
            new() { Title = "Freeze", EventStart = At(12, 0), EventEnd = At(14, 0), IsAllDay = true }
        }));

        cut.FindAll(".event").Select(element => element.GetAttribute("aria-label")).Should().BeEquivalentTo(
            $"Review, {FormatDate(12)}, {FormatTime(9)} to {FormatTime(10)}, Room 2",
            $"Late shift, {FormatDate(12)}, {FormatTime(22)} to {FormatDate(13)}, {FormatTime(0)}",
            $"Holiday, {FormatDate(12)}, all day",
            $"Freeze, {FormatDate(12)} to {FormatDate(13)}, all day");
    }

    [Fact]
    public void Templated_Events_Are_Named_By_Their_Content_And_Described_By_Their_Date() {
        var cut = RenderScheduler(NTSchedulerView.Week, parameters => parameters
            .Add(p => p.EventClicked, _ => { })
            .Add(p => p.EventTemplate, @event => $"<span>Custom {@event.Title}</span>"));

        var element = cut.Find(".event-timed");
        element.HasAttribute("aria-label").Should().BeFalse();
        element.TextContent.Should().Contain("Custom Review");
        element.GetAttribute("aria-description").Should().Be($"Review, {FormatDate(12)}, {FormatTime(9)} to {FormatTime(10)}");
    }

    [Theory]
    [InlineData(15)]
    [InlineData(45)]
    [InlineData(90)]
    public void Keyboard_Click_Reports_The_Named_Slot_Start_For_Any_Snap_Interval(int snapMinutes) {
        DateTimeOffset? clicked = null;
        var cut = RenderScheduler(NTSchedulerView.Day, parameters => parameters
            .Add(p => p.DragSnapMinutes, snapMinutes)
            .Add(p => p.SlotClicked, slot => clicked = slot));

        cut.Find("[data-nt-scheduler-drop-slot='840']").Click(new MouseEventArgs { OffsetY = 0 });

        clicked.Should().Be(At(12, 14));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Root_Tells_The_Script_Whether_Slots_Are_Clickable(bool clickable) {
        var cut = RenderScheduler(NTSchedulerView.Week, parameters => {
            if (clickable) {
                parameters.Add(p => p.SlotClicked, _ => { });
            }
        });

        cut.Find("[data-nt-scheduler='true']").GetAttribute("data-nt-scheduler-slot-click-enabled").Should().Be(clickable ? "true" : "false");
    }

    private IRenderedComponent<NTScheduler<NTEvent>> RenderScheduler(NTSchedulerView view, Action<ComponentParameterCollectionBuilder<NTScheduler<NTEvent>>>? configure = null) {
        return Render<NTScheduler<NTEvent>>(parameters => {
            parameters
                .Add(p => p.Events, new List<NTEvent> {
                    new() { Title = "Review", EventStart = At(12, 9), EventEnd = At(12, 10) },
                    new() { Title = "Holiday", EventStart = At(13, 0), EventEnd = At(14, 0), IsAllDay = true }
                })
                .Add(p => p.Date, At(12, 12))
                .Add(p => p.TimeZone, TimeZoneInfo.Utc)
                .Add(p => p.View, view)
                .Add(p => p.HideDateControls, true);
            configure?.Invoke(parameters);
        });
    }

    private static DateTimeOffset At(int day, int hour) => new(2024, 6, day, hour, 0, 0, TimeSpan.Zero);

    private static string FormatDate(int day) => new DateOnly(2024, 6, day).ToString("dddd, MMMM d, yyyy", CultureInfo.CurrentCulture);

    private static string FormatTime(int hour) => new TimeOnly(hour, 0).ToString("t", CultureInfo.CurrentCulture);
}
