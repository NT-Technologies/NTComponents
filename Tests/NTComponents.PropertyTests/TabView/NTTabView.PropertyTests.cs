using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace NTComponents.PropertyTests.TabView;

public class NTTabView_PropertyTests {
    // Values that a URL has to escape
    private static readonly Gen<string> _value = Gen.OneOf("overview", "Overview", "a&b", "a=b", "a+b", "50% off", "#1", "é", "a b", "?");

    // Tabs appear once they have all registered, which waits for the thread pool that other properties keep busy.
    private static readonly TimeSpan _registration = TimeSpan.FromSeconds(30);

    [Fact]
    public void AnyTabNamedInTheUrl_OpensIfItCan() {
        Gen.Select(Gen.Select(_value, Gen.Bool).Array[1, 5], _value, Gen.OneOf("", "x=1&", "tabs=9&x&", "%&"), Gen.OneOf("", "&x=2", "#tab=9")).Sample((tabs, wanted, before, after) => {
            // Arrange
            using var context = CreateContext($"https://example.test/?{before}tab={Uri.EscapeDataString(wanted)}{after}");

            // Act
            var cut = Render(context, tabs);

            // Assert: the first match opens, or else the first tab that can
            var expected = Array.FindIndex(tabs, tab => !tab.Item2 && string.Equals(tab.Item1, wanted, StringComparison.OrdinalIgnoreCase));
            expected = expected >= 0 ? expected : Array.FindIndex(tabs, tab => !tab.Item2);
            cut.WaitForAssertion(() => cut.FindAll("[role=tab]").Should().HaveCount(tabs.Length), _registration);
            Selected(cut).Should().Equal(expected >= 0 ? [expected] : []);
        });
    }

    [Fact]
    public void AnyUrl_OpensOneTab() {
        Gen.String[Gen.OneOf(Gen.OneOf(['t', 'a', 'b', '=', '&', '%', '+', '?', '#']), Gen.Char['!', '~']), 0, 20].Sample(query => {
            // Arrange
            using var context = CreateContext("https://example.test/?" + query);

            // Act
            var cut = Render(context, [("a", false), ("b", false)]);

            // Assert
            cut.WaitForAssertion(() => cut.FindAll("[role=tab]").Should().HaveCount(2), _registration);
            Selected(cut).Should().ContainSingle();
        });
    }

    private static BunitContext CreateContext(string uri) {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.SetRendererInfo(new RendererInfo("Server", true));
        context.Services.GetRequiredService<NavigationManager>().NavigateTo(uri);
        return context;
    }

    private static IRenderedComponent<NTTabView> Render(BunitContext context, (string Value, bool Disabled)[] tabs) => context.Render<NTTabView>(parameters => {
        parameters.Add(view => view.QueryParameterName, "tab");
        for (var index = 0; index < tabs.Length; index++) {
            var (value, disabled) = tabs[index];
            var label = $"Tab {index}";
            parameters.AddChildContent<NTTab>(tab => tab.Add(t => t.Label, label).Add(t => t.Value, value).Add(t => t.Disabled, disabled));
        }
    });

    private static IEnumerable<int> Selected(IRenderedComponent<NTTabView> cut) => cut.FindAll("[role=tab]").Select((tab, index) => (tab, index)).Where(item => item.tab.GetAttribute("aria-selected") == "true").Select(item => item.index);
}
