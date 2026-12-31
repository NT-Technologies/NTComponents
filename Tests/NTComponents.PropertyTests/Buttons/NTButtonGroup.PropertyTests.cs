using Microsoft.AspNetCore.Components;

namespace NTComponents.PropertyTests.Buttons;

public class NTButtonGroup_PropertyTests {
    // Up to five items, some disabled or selected by default, and the items clicked in turn
    private static readonly Gen<((bool Disabled, bool Default)[] Items, int[] Clicks, bool SelectionRequired)> _scenario = Gen.Select(Gen.Select(Gen.Bool, Gen.Frequency((3, Gen.Const(false)), (1, Gen.Const(true)))).Array[1, 5], Gen.Int[0, 4].Array[0, 10], Gen.Bool);

    [Fact]
    public void SingleSelection_AnyClicks_SelectTheClickedItemOrClearIt() => _scenario.Sample((items, clicks, selectionRequired) => SelectsLikeTheModel(index => $"key {index}", items, clicks, selectionRequired));

    [Fact]
    public void SingleSelectionOfNumbers_AnyClicks_SelectTheClickedItemOrClearIt() => _scenario.Sample((items, clicks, selectionRequired) => SelectsLikeTheModel(index => index, items, clicks, selectionRequired));

    [Fact]
    public void MultipleSelection_AnyClicks_ToggleTheClickedItem() {
        _scenario.Sample((items, clicks, selectionRequired) => {
            // Arrange
            using var context = CreateContext();
            var cut = Render(context, index => index, items, parameters => parameters.Add(group => group.SelectionMode, NTButtonGroupSelectionMode.Multiple).Add(group => group.SelectionRequired, selectionRequired));
            var selected = Enumerable.Range(0, items.Length).Where(index => items[index].Default).ToList();
            if (selected.Count == 0 && selectionRequired) {
                selected = FirstEnabled(items);
            }

            Pressed(cut).Should().Equal(selected);

            foreach (var click in clicks.Where(click => click < items.Length)) {
                // Act
                cut.FindAll("button")[click].Click();

                // The model: a required selection keeps its last item
                if (!items[click].Disabled && !(selectionRequired && selected is [var last] && last == click) && !selected.Remove(click)) {
                    selected.Add(click);
                }

                // Assert
                Pressed(cut).Should().BeEquivalentTo(selected);
            }
        });
    }

    private static void SelectsLikeTheModel<TKey>(Func<int, TKey> key, (bool Disabled, bool Default)[] items, int[] clicks, bool selectionRequired) {
        // Arrange
        using var context = CreateContext();
        var cut = Render(context, key, items, parameters => parameters.Add(group => group.SelectionRequired, selectionRequired));
        List<int> selected = Array.FindIndex(items, item => item.Default) is >= 0 and var index ? [index] : selectionRequired ? FirstEnabled(items) : [];
        Pressed(cut).Should().Equal(selected);

        foreach (var click in clicks.Where(click => click < items.Length)) {
            // Act
            cut.FindAll("button")[click].Click();

            // The model: clicking the selected item clears it, unless a selection is required
            if (!items[click].Disabled) {
                selected = selected.Contains(click) && !selectionRequired ? [] : [click];
            }

            // Assert
            Pressed(cut).Should().Equal(selected);
        }
    }

    private static BunitContext CreateContext() {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.SetRendererInfo(new RendererInfo("Server", true));
        return context;
    }

    private static List<int> FirstEnabled((bool Disabled, bool Default)[] items) => Array.FindIndex(items, item => !item.Disabled) is >= 0 and var index ? [index] : [];

    private static IEnumerable<int> Pressed<TKey>(IRenderedComponent<NTButtonGroup<TKey>> cut) => cut.FindAll("button").Select((button, index) => (button, index)).Where(item => item.button.GetAttribute("aria-pressed") == "true").Select(item => item.index);

    private static IRenderedComponent<NTButtonGroup<TKey>> Render<TKey>(BunitContext context, Func<int, TKey> key, (bool Disabled, bool Default)[] items, Action<ComponentParameterCollectionBuilder<NTButtonGroup<TKey>>> configure) => context.Render<NTButtonGroup<TKey>>(parameters => {
        parameters.Add(group => group.AriaLabel, "Group");
        configure(parameters);
        for (var index = 0; index < items.Length; index++) {
            var itemIndex = index;
            parameters.AddChildContent<NTButtonGroupItem<TKey>>(item => item.Add(i => i.Key, key(itemIndex)).Add(i => i.Label, $"Item {itemIndex}").Add(i => i.Disabled, items[itemIndex].Disabled).Add(i => i.IsDefaultSelected, items[itemIndex].Default));
        }
    });
}
