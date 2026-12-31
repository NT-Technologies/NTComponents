using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace NTComponents.PropertyTests.Wizard;

public class NTWizard_PropertyTests {
    [Fact]
    public void AnyClicks_MoveOnlyToEnabledStepsThatWereVisitedOrComeNext() {
        Gen.Select(Gen.Bool.Array[1, 6], Gen.OneOf(Gen.Const(-1), Gen.Const(-2), Gen.Int[0, 5]).Array[0, 12]).Sample((disabled, clicks) => {
            // Arrange: the first step is always enabled
            disabled[0] = false;
            using var context = CreateContext();
            var cut = context.Render<WizardHost>(parameters => parameters.Add(host => host.Steps, [.. disabled.Select((isDisabled, index) => ($"Step {index}", isDisabled))]));
            var current = 0;
            var visited = new HashSet<int> { 0 };

            foreach (var click in clicks) {
                // Act: -1 is Next, -2 is Previous, and anything else is a step's own tab
                var button = click switch {
                    -1 => cut.FindAll("button").SingleOrDefault(candidate => candidate.TextContent.Contains("Next")),
                    -2 => cut.FindAll("button").SingleOrDefault(candidate => candidate.TextContent.Contains("Previous")),
                    _ => cut.FindAll("[role=tab]").ElementAtOrDefault(click)
                };
                if (button?.HasAttribute("disabled") == false) {
                    button.Click();
                }

                // The model
                var enabled = Enumerable.Range(0, disabled.Length).Where(index => !disabled[index]).ToArray();
                var next = enabled.FirstOrDefault(index => index > current, current);
                current = click switch {
                    -1 => next,
                    -2 => enabled.LastOrDefault(index => index < current, current),
                    _ when enabled.Contains(click) && (visited.Contains(click) || click == next) => click,
                    _ => current
                };
                visited.Add(current);

                // Assert
                CurrentStep(cut).Should().Be($"Step {current}");
            }
        });
    }

    // Each page is the set of steps shown, out of seven that always keep the same order.
    [Fact]
    public void AnySequenceOfPages_KeepsTheirOrderAndTheCurrentStepAndTellsTheParentItsIndex() {
        Gen.Select(Gen.Int[1, 127].Array[2, 6], Gen.Int[0, 6]).Sample((pages, clicks) => {
            // Arrange
            using var context = CreateContext();
            var active = 0;
            var shown = StepsOf(pages[0]);
            var cut = context.Render<WizardHost>(parameters => parameters.Add(host => host.Steps, shown).Add(host => host.ActiveStepIndexChanged, index => active = index));
            for (var click = 0; click < clicks && click < shown.Count - 1; click++) {
                cut.FindAll("button").Single(candidate => candidate.TextContent.Contains("Next")).Click();
            }

            var current = shown[Math.Min(clicks, shown.Count - 1)];

            foreach (var page in pages.Skip(1)) {
                // Act
                var previous = shown;
                shown = StepsOf(page);
                cut.Render(parameters => parameters.Add(host => host.Steps, shown));

                // The model: a current step that goes away gives its place to what follows the last step before it that stays
                if (!shown.Contains(current)) {
                    var before = previous.TakeWhile(step => step != current).LastOrDefault(shown.Contains);
                    current = shown[Math.Min(shown.IndexOf(before) + 1, shown.Count - 1)];
                }

                // Assert
                cut.FindAll(".nt-wizard-step-label").Select(label => label.TextContent.Trim()).Should().Equal(shown.Select(step => step.Title));
                CurrentStep(cut).Should().Be(current.Title);
                active.Should().Be(shown.IndexOf(current));
            }
        });
    }

    private static List<(string Title, bool Disabled)> StepsOf(int page) => [.. Enumerable.Range(0, 7).Where(index => (page & (1 << index)) != 0).Select(index => ($"Step {index}", false))];

    [Fact]
    public void RemovingALaterStep_KeepsTheCurrentStep() => Gen.Select(Gen.Int[0, 3], Gen.Int[0, 2], Gen.Int[0, 2]).Sample((current, between, after) => ShowsAfterRemoving(current + between + after + 2, current, current + between + 1, current));

    [Fact]
    public void RemovingTheCurrentStep_ShowsTheNextOneOrTheLast() => Gen.Select(Gen.Int[0, 3], Gen.Int[0, 2]).Where((current, after) => current + after > 0).Sample((current, after) => ShowsAfterRemoving(current + after + 1, current, current, after > 0 ? current + 1 : current - 1));

    [Fact]
    public void RemovingAnEarlierStep_KeepsTheCurrentStep() => Gen.Select(Gen.Int[0, 2], Gen.Int[0, 2], Gen.Int[0, 2]).Sample((before, between, after) => ShowsAfterRemoving(before + between + after + 2, before + between + 1, before, before + between + 1));

    private static void ShowsAfterRemoving(int count, int current, int removed, int expected) {
        // Arrange
        using var context = CreateContext();
        var steps = Enumerable.Range(0, count).Select(index => ($"Step {index}", false)).ToList();
        var cut = context.Render<WizardHost>(parameters => parameters.Add(host => host.Steps, steps));
        for (var index = 0; index < current; index++) {
            cut.FindAll("button").Single(candidate => candidate.TextContent.Contains("Next")).Click();
        }

        // Act
        cut.Render(parameters => parameters.Add(host => host.Steps, [.. steps.Where((_, index) => index != removed)]));

        // Assert
        CurrentStep(cut).Should().Be($"Step {expected}");
    }

    private static BunitContext CreateContext() {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.SetRendererInfo(new RendererInfo("Server", true));
        return context;
    }

    private static string CurrentStep(IRenderedComponent<WizardHost> cut) => cut.Find(".nt-wizard-content").TextContent.Trim();

    /// <summary>A page that decides which steps its wizard has.</summary>
    private sealed class WizardHost : ComponentBase {
        [Parameter, EditorRequired]
        public IReadOnlyList<(string Title, bool Disabled)> Steps { get; set; } = [];

        [Parameter]
        public EventCallback<int> ActiveStepIndexChanged { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder) {
            builder.OpenComponent<NTWizard>(0);
            builder.AddAttribute(2, nameof(NTWizard.ActiveStepIndexChanged), ActiveStepIndexChanged);
            builder.AddAttribute(1, nameof(NTWizard.ChildContent), (RenderFragment)(steps => {
                foreach (var (title, disabled) in Steps) {
                    steps.OpenComponent<NTWizardStep>(0);
                    steps.SetKey(title);
                    steps.AddAttribute(1, nameof(NTWizardStep.Title), title);
                    steps.AddAttribute(2, nameof(NTWizardStep.Disabled), disabled);
                    steps.AddAttribute(3, nameof(NTWizardStep.ChildContent), (RenderFragment)(content => content.AddContent(0, title)));
                    steps.CloseComponent();
                }
            }));
            builder.CloseComponent();
        }
    }
}
