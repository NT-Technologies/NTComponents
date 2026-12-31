namespace NTComponents.Tests.Buttons.NTButtonGroup;

public class NTButtonGroupNumberKeys_Tests : BunitContext {
    [Fact]
    public void RequiredSelection_StartsOnTheFirstItem() {
        // Act
        var cut = RenderGroup(selectionRequired: true, [1, 2]);

        // Assert
        cut.FindAll("button")[0].GetAttribute("aria-pressed").Should().Be("true");
    }

    [Fact]
    public void SelectedItemClickedAgain_LeavesNothingSelected() {
        // Arrange
        var cut = RenderGroup(selectionRequired: false, [0, 1]);

        // Act
        cut.FindAll("button")[1].Click();
        cut.FindAll("button")[1].Click();

        // Assert
        cut.FindAll("button[aria-pressed=true]").Should().BeEmpty();
    }

    // The parent's int starts at 0, which names an item only when one has that key.
    [Theory]
    [InlineData(1, 1, 2)]
    [InlineData(0, 1, 0)]
    public void RequiredSelectionBoundToZero_SelectsItsItemOrTheFirst(int expected, params int[] keys) {
        // Act
        var cut = RenderGroup(selectionRequired: true, keys, parameters => parameters.Add(group => group.SelectedKey, 0));

        // Assert
        cut.Find("button[aria-pressed=true] .nt-button-label").TextContent.Should().Be($"Item {expected}");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ClearedSelectionOfABoundGroup_StaysCleared(int key) {
        // Arrange
        var bound = key;
        IRenderedComponent<NTButtonGroup<int>> cut = null!;
        cut = RenderGroup(selectionRequired: false, [0, 1], parameters => parameters.Add(group => group.SelectedKey, key).Add(group => group.SelectedKeyChanged, value => bound = value));

        // Act: the parent passes back the key it was given
        cut.FindAll("button")[key].Click();
        cut.Render(parameters => parameters.Add(group => group.SelectedKey, bound));

        // Assert
        cut.FindAll("button[aria-pressed=true]").Should().BeEmpty();
    }

    [Fact]
    public void ClearedDefaultItem_StaysClearedWhenTheParentRendersAgain() {
        // Arrange
        var cut = Render<NTButtonGroup<int>>(parameters => parameters
            .Add(group => group.AriaLabel, "Group")
            .Add(group => group.SelectedKey, 0)
            .AddChildContent<NTButtonGroupItem<int>>(item => item.Add(i => i.Key, 1).Add(i => i.Label, "One").Add(i => i.IsDefaultSelected, true)));

        // Act
        cut.Find("button[aria-pressed=true]").Click();
        cut.Render(parameters => parameters.Add(group => group.SelectedKey, 0));

        // Assert
        cut.FindAll("button[aria-pressed=true]").Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClearedWhileTheParentStillPassesTheOldKey_StaysCleared(bool hasDefaultItem) {
        // Arrange: the parent saves before it changes its own key, and renders again meanwhile
        var saved = new TaskCompletionSource();
        IRenderedComponent<NTButtonGroup<int>> cut = null!;
        void Pass(int key) => cut.Render(parameters => parameters.Add(group => group.SelectedKey, key));
        cut = Render<NTButtonGroup<int>>(parameters => parameters
            .Add(group => group.AriaLabel, "Group")
            .Add(group => group.SelectedKey, 2)
            .Add(group => group.SelectedKeyChanged, async key => {
                Pass(2);
                await saved.Task;
                Pass(key);
            })
            .AddChildContent<NTButtonGroupItem<int>>(item => item.Add(i => i.Key, hasDefaultItem ? 1 : 0).Add(i => i.Label, "Other").Add(i => i.IsDefaultSelected, hasDefaultItem))
            .AddChildContent<NTButtonGroupItem<int>>(item => item.Add(i => i.Key, 2).Add(i => i.Label, "Two")));

        // Act
        var click = cut.FindAll("button")[1].ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        saved.SetResult();
        await click;

        // Assert
        cut.FindAll("button[aria-pressed=true]").Should().BeEmpty();
    }

    [Fact]
    public void ParentThatRefusesAClear_CanStillSelectTheItemWithKeyZeroLater() {
        // Arrange: the parent ignores the change, so it keeps passing 1
        var cut = RenderGroup(selectionRequired: false, [0, 1], parameters => parameters.Add(group => group.SelectedKey, 1).Add(group => group.SelectedKeyChanged, _ => { }));
        cut.FindAll("button")[1].Click();
        cut.Render(parameters => parameters.Add(group => group.SelectedKey, 1));

        // Act
        cut.Render(parameters => parameters.Add(group => group.SelectedKey, 0));

        // Assert
        cut.FindAll("button")[0].GetAttribute("aria-pressed").Should().Be("true");
    }

    [Theory]
    [InlineData(NTButtonGroupSelectionMode.Single)]
    [InlineData(NTButtonGroupSelectionMode.Multiple)]
    public void RequiredSelection_StartsOnTheDefaultItemRatherThanTheFirst(NTButtonGroupSelectionMode mode) {
        // Act
        var cut = Render<NTButtonGroup<string>>(parameters => parameters
            .Add(group => group.AriaLabel, "Group")
            .Add(group => group.SelectionRequired, true)
            .Add(group => group.SelectionMode, mode)
            .AddChildContent<NTButtonGroupItem<string>>(item => item.Add(i => i.Key, "a").Add(i => i.Label, "First"))
            .AddChildContent<NTButtonGroupItem<string>>(item => item.Add(i => i.Key, "b").Add(i => i.Label, "Default").Add(i => i.IsDefaultSelected, true)));

        // Assert
        cut.FindAll("button[aria-pressed=true] .nt-button-label").Should().ContainSingle().Which.TextContent.Should().Be("Default");
    }

    [Fact]
    public void RemovedSelectedItem_DoesNotSelectTheItemWithKeyZero() {
        // Arrange
        var cut = RenderGroup(selectionRequired: false, [0, 1]);
        cut.FindAll("button")[1].Click();

        // Act
        cut.Render(parameters => parameters.AddChildContent<NTButtonGroupItem<int>>(item => item.Add(i => i.Key, 0).Add(i => i.Label, "Item 0")));

        // Assert
        cut.FindAll("button").Should().ContainSingle().Which.GetAttribute("aria-pressed").Should().Be("false");
    }

    private IRenderedComponent<NTButtonGroup<int>> RenderGroup(bool selectionRequired, int[] keys, Action<ComponentParameterCollectionBuilder<NTButtonGroup<int>>>? configure = null) => Render<NTButtonGroup<int>>(parameters => {
        parameters.Add(group => group.AriaLabel, "Group").Add(group => group.SelectionRequired, selectionRequired);
        configure?.Invoke(parameters);
        foreach (var key in keys) {
            parameters.AddChildContent<NTButtonGroupItem<int>>(item => item.Add(i => i.Key, key).Add(i => i.Label, $"Item {key}"));
        }
    });
}
