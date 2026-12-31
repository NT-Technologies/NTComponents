using Microsoft.AspNetCore.Components;
using NTComponents.PropertyTests.Support;
using NTComponents.Scheduler;
using System.Globalization;

namespace NTComponents.PropertyTests.Scheduler;

public class NTScheduler_PropertyTests {
    private const int MinutesPerDay = 1440;
    private static readonly DateTimeOffset _monday = new(2024, 6, 10, 0, 0, 0, TimeSpan.Zero);

    // Quarter-hour times in and around one week, so events overlap, touch, cross midnight, and lie outside the view.
    private static readonly Gen<NTEvent> _event = Gen.Select(Gen.Int[-96, 8 * 96], Gen.OneOf(Gen.Int[1, 12], Gen.Int[1, 300]), Gen.Frequency((4, Gen.Const(false)), (1, Gen.Const(true)))).Select((start, length, isAllDay) => new NTEvent {
        Title = "Event",
        EventStart = _monday.AddMinutes(start * 15),
        EventEnd = _monday.AddMinutes((start + length) * 15),
        IsAllDay = isAllDay
    });

    private static readonly Gen<List<NTEvent>> _events = _event.List[0, 12];

    [Fact]
    public void AnyTimedEvents_FillTheirOwnMinutesWithoutCoveringEachOther() => _events.Sample(events => {
        // Arrange
        using var context = CreateContext();

        // Act
        var cut = Render(context, events, NTSchedulerView.Week);

        // Assert
        foreach (var day in cut.FindAll(".timed-day")) {
            var dayStart = DayStart(day.GetAttribute("data-nt-scheduler-drop-date")!);
            var shown = day.QuerySelectorAll("[data-nt-scheduler-event-id]").Select(Segment.Read).ToArray();

            shown.Select(segment => (segment.EventId, segment.Start, segment.End)).Should().BeEquivalentTo(events
                .Where(@event => !@event.IsAllDay && @event.EventStart < dayStart.AddDays(1) && @event.EventEnd > dayStart)
                .Select(@event => (@event.Id, Minute(@event.EventStart), Minute(@event.EventEnd))));
            shown.Should().OnlyContain(segment => segment.Lane >= 1 && segment.Lane <= segment.LaneCount);
            foreach (var (first, second) in shown.SelectMany((first, index) => shown.Skip(index + 1).Select(second => (first, second)))) {
                if (first.Start < second.End && second.Start < first.End) {
                    first.Lane.Should().NotBe(second.Lane, "overlapping events share a lane");
                    first.LaneCount.Should().Be(second.LaneCount, "overlapping events have different widths");
                }
            }

            int Minute(DateTimeOffset time) => (int)Math.Clamp((time - dayStart).TotalMinutes, 0, MinutesPerDay);
        }
    });

    [Fact]
    public void AnyEventsInAMonth_AreEachShownOrCountedAsHiddenOnEveryDayTheyCover() {
        _events.Sample(events => {
            // Arrange
            using var context = CreateContext();

            // Act
            var cut = Render(context, events, NTSchedulerView.Month);

            // Assert
            foreach (var week in cut.FindAll(".month-week")) {
                var days = week.QuerySelectorAll(".month-day");
                var shown = week.QuerySelectorAll("[data-nt-scheduler-event-id]").Select(Segment.Read).ToArray();
                for (var column = 1; column <= days.Length; column++) {
                    var dayStart = DayStart(days[column - 1].GetAttribute("data-nt-scheduler-drop-date")!);
                    var covering = events.Count(@event => @event.EventStart < dayStart.AddDays(1) && @event.EventEnd > dayStart);
                    var shownOnDay = shown.Where(segment => segment.Column <= column && column < segment.Column + segment.Span).ToArray();
                    var more = week.QuerySelectorAll(".more-events").SingleOrDefault(button => button.GetAttribute("style") == $"grid-column: {column};");
                    var hidden = more is null ? 0 : int.Parse(more.TextContent.Trim('+').Split(' ')[0], CultureInfo.InvariantCulture);

                    (shownOnDay.Length + hidden).Should().Be(covering);
                    shownOnDay.Select(segment => segment.Lane).Should().OnlyHaveUniqueItems();
                }
            }
        });
    }

    [Fact]
    public void AnyDrop_MovesTheEventToTheTargetAndKeepsItsLength() {
        Gen.Select(_event, Gen.Int[0, 27], Gen.OneOf(Gen.Int[0, MinutesPerDay - 15], Gen.Int)).Sample((@event, day, minutes) => {
            // Arrange
            using var context = CreateContext();
            var cut = Render(context, [@event], NTSchedulerView.Week);
            var length = @event.EventEnd - @event.EventStart;
            var target = _monday.AddDays(day);

            // Act
            cut.Instance.NotifyEventDroppedAsync(@event.Id.ToString(CultureInfo.InvariantCulture), target.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), minutes).GetAwaiter().GetResult();

            // Assert
            @event.EventStart.Should().Be(target.AddMinutes(Math.Clamp(minutes, 0, MinutesPerDay - 15)));
            (@event.EventEnd - @event.EventStart).Should().Be(length);
        });
    }

    [Fact]
    public void AnyResizeOfAOneDayEvent_StaysInItsDayAndKeepsTheOtherEdge() {
        Gen.Select(Gen.Int[0, 95], Gen.Int[1, 96], Gen.Int[-100, MinutesPerDay + 100], Gen.Bool).Sample((start, length, minutes, resizesStart) => {
            // Arrange
            using var context = CreateContext();
            var end = Math.Min(start + length, 96);
            var @event = new NTEvent { Title = "Event", EventStart = _monday.AddMinutes(start * 15), EventEnd = _monday.AddMinutes(end * 15) };
            var cut = Render(context, [@event], NTSchedulerView.Week);

            // Act
            cut.Instance.NotifyEventResizedAsync(@event.Id.ToString(CultureInfo.InvariantCulture), resizesStart ? minutes : null, resizesStart ? null : minutes).GetAwaiter().GetResult();

            // Assert
            @event.EventStart.Should().Be(_monday.AddMinutes(resizesStart ? Math.Clamp(minutes, 0, end * 15 - 15) : start * 15));
            @event.EventEnd.Should().Be(_monday.AddMinutes(resizesStart ? end * 15 : Math.Clamp(minutes, start * 15 + 15, MinutesPerDay)));
        });
    }

    [Fact]
    public void DateAwayFromTheFirstAndLastMonth_IsShownInEveryView() => Gen.Select(Gen.Int[31, DateOnly.MaxValue.DayNumber - 60], Gen.Enum<NTSchedulerView>(), Gen.Enum<DayOfWeek>()).Sample(IsShown);

    [Fact]
    public void AnyDate_IsShownInEveryView() => Gen.Select(Gen.OneOf(Gen.Int[0, 60], Gen.Int[DateOnly.MaxValue.DayNumber - 60, DateOnly.MaxValue.DayNumber]), Gen.Enum<NTSchedulerView>(), Gen.Enum<DayOfWeek>()).Sample(IsShown);

    private static void IsShown(int dayNumber, NTSchedulerView view, DayOfWeek startViewOn) {
        // Arrange
        using var context = CreateContext();
        var date = DateOnly.FromDayNumber(dayNumber);

        // Act
        var cut = Render(context, [], view, parameters => parameters
            .Add(scheduler => scheduler.Date, new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero))
            .Add(scheduler => scheduler.StartViewOn, startViewOn));

        // Assert
        cut.FindAll($"[data-nt-scheduler-drop-date='{date:yyyy-MM-dd}']").Should().NotBeEmpty();
    }

    private static BunitContext CreateContext() {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.SetRendererInfo(new RendererInfo("Server", true));
        return context;
    }

    private static IRenderedComponent<NTScheduler<NTEvent>> Render(BunitContext context, List<NTEvent> events, NTSchedulerView view, Action<ComponentParameterCollectionBuilder<NTScheduler<NTEvent>>>? configure = null) => context.Render<NTScheduler<NTEvent>>(parameters => {
        parameters
            .Add(scheduler => scheduler.Events, events)
            .Add(scheduler => scheduler.View, view)
            .Add(scheduler => scheduler.TimeZone, TimeZoneInfo.Utc)
            .Add(scheduler => scheduler.HideDateControls, true)
            .Add(scheduler => scheduler.AllowDraggingEvents, true);
        if (configure is null) {
            parameters.Add(scheduler => scheduler.Date, _monday);
        }
        else {
            configure(parameters);
        }
    });

    private static DateTimeOffset DayStart(string date) => new(DateTime.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture), TimeSpan.Zero);

    /// <summary>The place of one rendered event, read from its style variables.</summary>
    private sealed record Segment(int EventId, int Column, int Span, int Lane, int LaneCount, int Start, int End) {
        public static Segment Read(AngleSharp.Dom.IElement element) {
            var variables = element.GetAttribute("style")!.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(style => style.Split(':', 2)).ToDictionary(pair => pair[0], pair => pair[1]);
            return new(int.Parse(element.GetAttribute("data-nt-scheduler-event-id")!, CultureInfo.InvariantCulture), Read("column-start"), Read("column-span"), Read("lane"), Read("lane-count"), Read("start-minute"), Read("end-minute"));

            int Read(string name) => variables.TryGetValue($"--event-{name}", out var value) ? int.Parse(value, CultureInfo.InvariantCulture) : 0;
        }
    }
}
