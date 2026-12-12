using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace NTComponents.Tests.GridView;

public class NTGridView_Tests : BunitContext {
    private static readonly Photo[] _photos = Enumerable.Range(0, 100).Select(index => new Photo($"Photo {index}")).ToArray();

    public NTGridView_Tests() {
        SetRendererInfo(new RendererInfo("Server", true));
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.GetRequiredService<NavigationManager>().NavigateTo("/photos");
    }

    private sealed record Photo(string Name);

    private static readonly RenderFragment<NTViewItemContext<Photo>> _template = context => builder => {
        builder.OpenElement(0, "span");
        builder.AddAttribute(1, "class", "ctx");
        builder.AddContent(2, $"{context.Item.Name}|{context.Index}|{context.Selected}|{context.Disabled}");
        builder.CloseElement();
    };

    private static readonly RenderFragment<NTViewItemContext<Photo>> _cardTemplate = context => builder => {
        builder.OpenComponent<NTGridItemContent>(0);
        builder.AddComponentParameter(1, nameof(NTGridItemContent.Headline), context.Item.Name);
        builder.CloseComponent();
    };

    private IRenderedComponent<NTGridView<Photo>> RenderGrid(IEnumerable<Photo>? items = null, Action<ComponentParameterCollectionBuilder<NTGridView<Photo>>>? configure = null, RenderFragment<NTViewItemContext<Photo>>? template = null) =>
        Render<NTGridView<Photo>>(parameters => {
            parameters.Add(grid => grid.ChildContent, template ?? _template);
            if (items is not null) {
                parameters.Add(grid => grid.Items, items);
            }
            configure?.Invoke(parameters);
        });

    private static string[] Names(IRenderedComponent<NTGridView<Photo>> cut) => cut.FindAll("li.nt-grid-view-item .ctx").Select(span => span.TextContent.Split('|')[0]).ToArray();

    [Fact]
    public void FirstRender_LoadsTheInitialItemsAsCardsWithPositionsAndIds() {
        var cut = RenderGrid(_photos, p => p.Add(g => g.InitialItemCount, 12).Add(g => g.MinItemWidth, "180px"));

        var root = cut.Find("nt-grid-view");
        root.ClassList.Should().Contain(["nt-grid-view", "nt-grid-view-filled"]);
        root.GetAttribute("style").Should().Contain("--nt-grid-view-min-item-width:180px");
        root.GetAttribute("data-has-more").Should().Be("true");
        root.GetAttribute("data-count").Should().Be("100");
        var items = cut.FindAll("li.nt-grid-view-item");
        items.Should().HaveCount(12);
        items[3].GetAttribute("data-nt-view-index").Should().Be("3");
        items[3].Id.Should().Be("ntg-item-3");
        cut.Find("li .ctx").TextContent.Should().Be("Photo 0|0|False|False");
        cut.FindAll(".nt-grid-view-show-more").Should().BeEmpty("interactive grids load as the user scrolls");
        cut.Find("[data-nt-grid-view-back-to-top]").GetAttribute("aria-label").Should().Be("Back to top");
    }

    [Theory]
    [InlineData(NTCardVariant.Elevated, "nt-grid-view-elevated")]
    [InlineData(NTCardVariant.Outlined, "nt-grid-view-outlined")]
    public void CardVariant_SetsTheCardStyle(NTCardVariant variant, string expectedClass) {
        var cut = RenderGrid(_photos, p => p.Add(g => g.CardVariant, variant));

        cut.Find("nt-grid-view").ClassList.Should().Contain(expectedClass);
    }

    [Fact]
    public void Layout_MarksMasonryGridsForThePageScript() {
        var cut = RenderGrid(_photos, p => p.Add(g => g.Layout, NTGridViewLayout.Masonry));
        cut.Find("nt-grid-view").ClassList.Should().Contain("nt-grid-view-masonry");

        cut.Render(p => p.Add(g => g.Layout, NTGridViewLayout.Standard));
        cut.Find("nt-grid-view").ClassList.Should().NotContain("nt-grid-view-masonry");
    }

    [Fact]
    public async Task LoadMoreAsync_AppendsTheRequestedItemsUntilTheSourceRunsOut() {
        var requests = new List<(int Start, int? Count)>();
        var cut = RenderGrid(configure: p => p.Add(g => g.InitialItemCount, 10).Add(g => g.ItemsProvider, request => {
            requests.Add((request.StartIndex, request.Count));
            return ValueTask.FromResult(new NTItemsProviderResult<Photo>(_photos.Take(25).Skip(request.StartIndex).Take(request.Count ?? 100).ToArray(), 25));
        }));

        await cut.InvokeAsync(() => cut.Instance.LoadMoreAsync(11));
        await cut.InvokeAsync(() => cut.Instance.LoadMoreAsync(11));
        await cut.InvokeAsync(() => cut.Instance.LoadMoreAsync(11));

        requests.Should().Equal((0, 10), (10, 11), (21, 11));
        cut.FindAll("li.nt-grid-view-item").Should().HaveCount(25);
        Names(cut)[24].Should().Be("Photo 24");
        cut.Find("nt-grid-view").HasAttribute("data-has-more").Should().BeFalse();
        cut.FindAll(".nt-grid-view-more").Should().BeEmpty();
    }

    [Fact]
    public async Task LoadMoreAsync_ShowsTheLoadingIndicatorWhileTheProviderWorks() {
        var pending = new TaskCompletionSource<NTItemsProviderResult<Photo>>();
        var first = true;
        var cut = RenderGrid(configure: p => p.Add(g => g.InitialItemCount, 4).Add(g => g.ItemsProvider, request => {
            if (first) {
                first = false;
                return ValueTask.FromResult(new NTItemsProviderResult<Photo>(_photos.Take(4).ToArray(), 100));
            }
            return new ValueTask<NTItemsProviderResult<Photo>>(pending.Task);
        }));

        var load = cut.InvokeAsync(() => cut.Instance.LoadMoreAsync(8));
        cut.WaitForAssertion(() => cut.Find("ul.nt-grid-view-items").GetAttribute("aria-busy").Should().Be("true"));
        cut.FindAll(".nt-grid-view-more .nt-loader").Should().ContainSingle();

        pending.SetResult(new NTItemsProviderResult<Photo>(_photos.Skip(4).Take(8).ToArray(), 100));
        await load;

        cut.WaitForAssertion(() => cut.FindAll("li.nt-grid-view-item").Should().HaveCount(12));
        cut.Find("ul.nt-grid-view-items").HasAttribute("aria-busy").Should().BeFalse();
    }

    [Fact]
    public void FirstRender_HonorsTheCountInTheUrl() {
        Services.GetRequiredService<NavigationManager>().NavigateTo("/photos?other=1&ntg-count=30");

        var cut = RenderGrid(_photos, p => p.Add(g => g.InitialItemCount, 12));

        cut.FindAll("li.nt-grid-view-item").Should().HaveCount(30);
    }

    [Fact]
    public void StaticRender_LinksToTheNextBatchAndItsFirstItem() {
        SetRendererInfo(new RendererInfo("Static", false));

        var cut = RenderGrid(_photos, p => p.Add(g => g.InitialItemCount, 12));

        var link = cut.Find("a.nt-grid-view-show-more");
        link.TextContent.Should().Be("Show more");
        link.GetAttribute("href").Should().EndWith("/photos?ntg-count=24#ntg-item-12");
        cut.Find("nt-grid-view").HasAttribute("data-has-more").Should().BeFalse("static grids can't load on their own");
        cut.FindAll(".nt-loader").Should().BeEmpty();
    }

    [Fact]
    public async Task RefreshAsync_ReloadsTheShownItemsOrStartsOver() {
        var items = _photos.ToList();
        var cut = RenderGrid(items, p => p.Add(g => g.InitialItemCount, 6));
        await cut.InvokeAsync(() => cut.Instance.LoadMoreAsync(6));
        items.Insert(0, new Photo("New"));

        await cut.Instance.RefreshAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Names(cut).Should().HaveCount(12).And.StartWith("New");
        cut.Find("nt-grid-view").GetAttribute("data-reset").Should().Be("0");

        await cut.Instance.RefreshAsync(resetToStart: true, Xunit.TestContext.Current.CancellationToken);
        Names(cut).Should().HaveCount(6);
        cut.Find("nt-grid-view").GetAttribute("data-reset").Should().Be("1");
    }

    [Fact]
    public void NewItems_ReloadAsManyItemsAsAreShown() {
        var cut = RenderGrid(_photos, p => p.Add(g => g.InitialItemCount, 6));
        cut.InvokeAsync(() => cut.Instance.LoadMoreAsync(4));

        cut.Render(p => p.Add(g => g.Items, _photos.Reverse().ToArray()));

        Names(cut).Should().HaveCount(10).And.StartWith("Photo 99");
    }

    [Fact]
    public void EmptySource_RendersTheEmptyText() {
        var cut = RenderGrid([], p => p.Add(g => g.EmptyText, "No photos yet"));

        cut.Find("li.nt-grid-view-empty").TextContent.Should().Be("No photos yet");
        cut.FindAll(".nt-grid-view-more").Should().BeEmpty();
    }

    [Theory]
    [InlineData(NTViewSelectionMode.Single, "radio_button_checked", "radio_button_unchecked")]
    [InlineData(NTViewSelectionMode.Multiple, "check_box", "check_box_outline_blank")]
    public void SelectableGrid_SelectsCardsAndDrawsTheControlInTheCardCorner(NTViewSelectionMode mode, string selectedIcon, string unselectedIcon) {
        IReadOnlyCollection<Photo>? selectedItems = null;
        var cut = RenderGrid(_photos.Take(3), p => p
            .Add(g => g.SelectionMode, mode)
            .Add(g => g.AriaLabel, "Choose photos")
            .Add(g => g.SelectedItemsChanged, items => selectedItems = items), _cardTemplate);
        string[] Icons() => cut.FindAll("li.nt-grid-view-item .nt-grid-item-content > .nt-grid-item-selection-control").Select(icon => icon.TextContent.Trim()).ToArray();

        cut.Find("ul.nt-grid-view-items").GetAttribute("role").Should().Be("listbox");
        Icons().Should().Equal(unselectedIcon, unselectedIcon, unselectedIcon);

        cut.FindAll("li.nt-grid-view-item")[1].Click();

        Icons().Should().Equal(unselectedIcon, selectedIcon, unselectedIcon);
        var item = cut.FindAll("li.nt-grid-view-item")[1];
        item.ClassList.Should().Contain("nt-grid-view-item-selected");
        item.GetAttribute("aria-selected").Should().Be("true");
        if (mode == NTViewSelectionMode.Multiple) {
            selectedItems.Should().ContainSingle().Which.Name.Should().Be("Photo 1");
        }
    }

    [Fact]
    public void CardControls_KeepTheirClicksFromTheCard() {
        var clicked = new List<string>();
        var pressed = new List<string>();
        RenderFragment<NTViewItemContext<Photo>> template = context => builder => {
            builder.OpenComponent<NTGridItemContent>(0);
            builder.AddComponentParameter(1, nameof(NTGridItemContent.Headline), context.Item.Name);
            builder.AddComponentParameter(2, nameof(NTGridItemContent.Trailing), (RenderFragment)(button => {
                button.OpenElement(0, "button");
                button.AddAttribute(1, "class", "more");
                button.AddAttribute(2, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => pressed.Add("more")));
                button.CloseElement();
            }));
            builder.AddComponentParameter(3, nameof(NTGridItemContent.Actions), (RenderFragment)(button => {
                button.OpenElement(0, "button");
                button.AddAttribute(1, "class", "save");
                button.AddAttribute(2, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => pressed.Add("save")));
                button.CloseElement();
            }));
            builder.CloseComponent();
        };
        var cut = RenderGrid(_photos.Take(1), p => p.Add(g => g.OnItemClicked, photo => clicked.Add(photo.Name)), template);

        cut.Find("button.more").Click();
        cut.Find("button.save").Click();
        clicked.Should().BeEmpty("the card's controls handle their own clicks");
        pressed.Should().Equal("more", "save");

        cut.Find(".nt-grid-item-headline").Click();
        clicked.Should().Equal("Photo 0");
    }

    [Fact]
    public void DisabledItems_AreNotFocusableOrClickable() {
        var clicked = new List<string>();
        var cut = RenderGrid(_photos.Take(3), p => p
            .Add(g => g.ItemDisabled, photo => photo.Name == "Photo 1")
            .Add(g => g.OnItemClicked, photo => clicked.Add(photo.Name)));

        var items = cut.FindAll("li.nt-grid-view-item");
        items[1].GetAttribute("aria-disabled").Should().Be("true");
        items[1].HasAttribute("tabindex").Should().BeFalse();
        items.Select(li => li.GetAttribute("tabindex")).Should().Equal("0", null, "-1");
        items[0].Click();

        clicked.Should().Equal("Photo 0");
    }

    [Fact]
    public void ItemHref_RendersEachCardAsALink() {
        var cut = RenderGrid(_photos.Take(2), p => p.Add(g => g.ItemHref, photo => $"/photos/{photo.Name}"));

        cut.FindAll("a.nt-grid-view-item-link").Select(a => a.GetAttribute("href")).Should().Equal("/photos/Photo 0", "/photos/Photo 1");
    }

    [Fact]
    public async Task AllowReorder_RendersHandlesAndRaisesMovesThenReloads() {
        var items = _photos.Take(5).ToList();
        NTViewItemMovedEventArgs<Photo>? moved = null;
        var cut = RenderGrid(items, p => p
            .Add(g => g.AllowReorder, true)
            .Add(g => g.OnItemMoved, args => {
                moved = args;
                args.ApplyTo(items);
            }));

        cut.FindAll("li.nt-grid-view-item > .nt-grid-view-item-body + .nt-grid-view-drag-handle").Should().HaveCount(5);
        cut.Find("nt-grid-view").GetAttribute("data-reorder").Should().Be("true");
        cut.Find("span[hidden]").TextContent.Should().Be("Press Alt and an arrow key to move this item.");

        await cut.InvokeAsync(() => cut.Instance.MoveItemAsync(0, 3));

        moved!.Item.Name.Should().Be("Photo 0");
        Names(cut).Should().Equal("Photo 1", "Photo 2", "Photo 3", "Photo 0", "Photo 4");
    }

    [Fact]
    public async Task MoveItemAsync_IgnoresMovesWhenReorderingIsOff() {
        var raised = false;
        var cut = RenderGrid(_photos.Take(3), p => p.Add(g => g.OnItemMoved, _ => raised = true));

        await cut.InvokeAsync(() => cut.Instance.MoveItemAsync(0, 1));

        raised.Should().BeFalse();
    }

    [Fact]
    public void ItemsAndItemsProviderTogether_Throw() {
        FluentActions.Invoking(() => RenderGrid(_photos, p => p.Add(g => g.ItemsProvider, _ => ValueTask.FromResult(new NTItemsProviderResult<Photo>([], 0)))))
            .Should().Throw<InvalidOperationException>().WithMessage("NTGridView requires either Items or ItemsProvider*");
    }
}
