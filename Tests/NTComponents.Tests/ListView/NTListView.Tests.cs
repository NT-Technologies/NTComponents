using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace NTComponents.Tests.ListView;

public class NTListView_Tests : BunitContext {
    private static readonly Fruit[] _fruit = [new("Apple"), new("Banana"), new("Cherry"), new("Date"), new("Elder")];

    public NTListView_Tests() {
        SetRendererInfo(new RendererInfo("Server", true));
        var module = JSInterop.SetupModule("./_content/NTComponents/ListView/NTListView.razor.js");
        module.SetupVoid("onLoad", _ => true).SetVoidResult();
        module.SetupVoid("onUpdate", _ => true).SetVoidResult();
        module.SetupVoid("onDispose", _ => true).SetVoidResult();
        JSInterop.SetupVoid("NTComponents.updateGridUri", _ => true).SetVoidResult();
    }

    private sealed record Fruit(string Name);

    private static readonly RenderFragment<NTViewItemContext<Fruit>> _template = context => builder =>
        {
            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "class", "ctx");
            builder.AddContent(2, $"{context.Item.Name}|{context.Index}|{context.Selected}|{context.Disabled}");
            builder.CloseElement();
        };

    private static readonly RenderFragment<NTViewItemContext<Fruit>> _slotTemplate = context => builder => {
        builder.OpenComponent<NTListItemContent>(0);
        builder.AddComponentParameter(1, nameof(NTListItemContent.Headline), context.Item.Name);
        builder.CloseComponent();
    };

    private IRenderedComponent<NTListView<Fruit>> RenderList(IEnumerable<Fruit>? items = null, Action<ComponentParameterCollectionBuilder<NTListView<Fruit>>>? configure = null, RenderFragment<NTViewItemContext<Fruit>>? template = null) =>
        Render<NTListView<Fruit>>(parameters => {
            parameters.Add(list => list.ChildContent, template ?? _template);
            if (items is not null) {
                parameters.Add(list => list.Items, items);
            }
            configure?.Invoke(parameters);
        });

    private static string[] Names(IRenderedComponent<NTListView<Fruit>> cut) => cut.FindAll("li.nt-list-item .ctx").Select(span => span.TextContent.Split('|')[0]).ToArray();

    [Fact]
    public void WithoutSelection_RendersPlainListWithoutOptionSemantics() {
        var cut = RenderList(_fruit);

        var list = cut.Find("ul.nt-list-view-items");
        list.HasAttribute("role").Should().BeFalse();
        list.HasAttribute("aria-multiselectable").Should().BeFalse();
        var item = cut.Find("li.nt-list-item");
        item.HasAttribute("role").Should().BeFalse();
        item.HasAttribute("aria-selected").Should().BeFalse();
        item.HasAttribute("tabindex").Should().BeFalse("a list with no action has no focus stops");
    }

    [Theory]
    [InlineData(NTViewSelectionMode.Single, false)]
    [InlineData(NTViewSelectionMode.Multiple, true)]
    public void WithSelection_RendersListboxOptionsWithSelectedState(NTViewSelectionMode mode, bool multiselectable) {
        var cut = RenderList(_fruit, p => p.Add(l => l.SelectionMode, mode).Add(l => l.SelectedItem, _fruit[1]).Add(l => l.SelectedItems, new[] { _fruit[1] }));

        var list = cut.Find("ul.nt-list-view-items");
        list.GetAttribute("role").Should().Be("listbox");
        list.GetAttribute("aria-multiselectable").Should().Be(multiselectable ? "true" : null);
        var options = cut.FindAll("li.nt-list-item");
        options.Select(o => o.GetAttribute("role")).Should().OnlyContain(role => role == "option");
        options.Select(o => o.GetAttribute("aria-selected")).Should().Equal("false", "true", "false", "false", "false");
    }

    [Fact]
    public void ChildContent_ReceivesAbsoluteIndexSelectedAndDisabledState() {
        var cut = RenderList(_fruit, p => p
            .Add(l => l.ShowPagination, true)
            .Add(l => l.PageSize, 2)
            .Add(l => l.PageIndex, 1)
            .Add(l => l.SelectionMode, NTViewSelectionMode.Single)
            .Add(l => l.SelectedItem, _fruit[3])
            .Add(l => l.ItemDisabled, fruit => fruit.Name == "Cherry"));

        cut.FindAll("li.nt-list-item .ctx").Select(span => span.TextContent).Should().Equal("Cherry|2|False|True", "Date|3|True|False");
    }

    [Fact]
    public void WithNoItems_RendersEmptyText() {
        var cut = RenderList([], p => p.Add(l => l.EmptyText, "Nothing here"));

        cut.FindAll("li.nt-list-item").Should().BeEmpty();
        cut.Find("li.nt-list-view-empty").TextContent.Should().Be("Nothing here");
    }

    [Fact]
    public void Pagination_ShowsOnlyTheCurrentPageWithPageLinks() {
        Services.GetRequiredService<NavigationManager>().NavigateTo("/fruit");

        var cut = RenderList(_fruit, p => p.Add(l => l.ShowPagination, true).Add(l => l.PageSize, 2));

        Names(cut).Should().Equal("Apple", "Banana");
        cut.Find("nav.nt-pagination.nt-list-view-pagination").GetAttribute("aria-label").Should().Be("List pagination");
        cut.FindAll("a.pagination-btn[aria-label^='Page']").Select(a => a.GetAttribute("href")).Should().Equal(
            "http://localhost/fruit?ntl-page=1", "http://localhost/fruit?ntl-page=2", "http://localhost/fruit?ntl-page=3");
        cut.Find("a[aria-label='Previous page']").GetAttribute("aria-disabled").Should().Be("true");
        cut.Find("a[aria-label='Next page']").GetAttribute("aria-disabled").Should().Be("false");
        cut.Find("a[aria-label='Last page']").GetAttribute("href").Should().Be("http://localhost/fruit?ntl-page=3");
        cut.Find("a[aria-current='page']").TextContent.Should().Be("1");
    }

    [Fact]
    public void FirstRender_ReadsThePageFromTheUrlQueryOverThePageIndexParameter() {
        Services.GetRequiredService<NavigationManager>().NavigateTo("/fruit?other=1&ntl-page=2");

        var cut = RenderList(_fruit, p => p.Add(l => l.ShowPagination, true).Add(l => l.PageSize, 2).Add(l => l.PageIndex, 0));

        Names(cut).Should().Equal("Cherry", "Date");
        cut.Find("a[aria-current='page']").TextContent.Should().Be("2");
    }

    [Fact]
    public void QueryPageIsIgnoredWithoutPagination() {
        Services.GetRequiredService<NavigationManager>().NavigateTo("/fruit?ntl-page=2");

        var cut = RenderList(_fruit);

        Names(cut).Should().Equal("Apple", "Banana", "Cherry", "Date", "Elder");
        cut.Instance.QueryParameters["ntl-page"].Should().BeNull();
    }

    [Fact]
    public void QueryPagePastTheEnd_ClampsToTheLastPageAndReportsIt() {
        Services.GetRequiredService<NavigationManager>().NavigateTo("/fruit?ntl-page=99");
        var reported = new List<int>();

        var cut = RenderList(_fruit, p => p
            .Add(l => l.ShowPagination, true)
            .Add(l => l.PageSize, 2)
            .Add(l => l.PageIndexChanged, EventCallback.Factory.Create<int>(this, reported.Add)));

        Names(cut).Should().Equal("Elder");
        reported.Should().Equal(2);
        cut.Find("a[aria-current='page']").TextContent.Should().Be("3");
        cut.Find("a[aria-label='Next page']").GetAttribute("aria-disabled").Should().Be("true");
    }

    [Fact]
    public void ClickingNextPage_LoadsThatPageNotifiesAndUpdatesTheBrowserUrl() {
        Services.GetRequiredService<NavigationManager>().NavigateTo("/fruit");
        var reported = new List<int>();
        var cut = RenderList(_fruit, p => p
            .Add(l => l.ShowPagination, true)
            .Add(l => l.PageSize, 2)
            .Add(l => l.PageIndexChanged, EventCallback.Factory.Create<int>(this, reported.Add)));

        cut.Find("a[aria-label='Next page']").Click();

        Names(cut).Should().Equal("Cherry", "Date");
        reported.Should().Equal(1);
        cut.Instance.QueryParameters["ntl-page"].Should().Be(2);
        var update = JSInterop.Invocations.Single(i => i.Identifier == "NTComponents.updateGridUri");
        update.Arguments[0].Should().Be("http://localhost/fruit?ntl-page=2");
        update.Arguments[1].Should().BeEquivalentTo(new[] { "ntl-page" });
    }

    [Fact]
    public void PickingAPageSize_ReloadsFromTheFirstPageAndKeepsThePickWhenTheParentRendersAgain() {
        var sizes = new List<int>();
        var pages = new List<int>();
        var cut = RenderList(_fruit, p => p
            .Add(l => l.ShowPagination, true)
            .Add(l => l.PageSize, 2)
            .Add(l => l.PageSizeOptions, new[] { 4 })
            .Add(l => l.PageSizeChanged, EventCallback.Factory.Create<int>(this, sizes.Add))
            .Add(l => l.PageIndexChanged, EventCallback.Factory.Create<int>(this, pages.Add)));
        cut.Find("a[aria-label='Next page']").Click();

        cut.Find(".nt-pagination-page-size span").TextContent.Should().Be("Items per page");
        cut.FindAll(".nt-pagination-page-size option").Select(option => option.TextContent).Should().Equal("2", "4");
        cut.Find(".nt-pagination-page-size select").Change("4");

        Names(cut).Should().Equal("Apple", "Banana", "Cherry", "Date");
        sizes.Should().Equal(4);
        pages.Should().Equal(1, 0);
        cut.Render(p => p.Add(l => l.PageSize, 2));
        Names(cut).Should().HaveCount(4);
    }

    [Fact]
    public void ClickingADisabledPageLink_StaysOnTheFirstPage() {
        var cut = RenderList(_fruit, p => p.Add(l => l.ShowPagination, true).Add(l => l.PageSize, 2));

        cut.Find("a[aria-label='Previous page']").Click();

        Names(cut).Should().Equal("Apple", "Banana");
        JSInterop.Invocations.Where(i => i.Identifier == "NTComponents.updateGridUri").Should().BeEmpty();
    }

    [Fact]
    public void ParentChangingPageIndex_MovesTheListAndWritesItToTheUrl() {
        var cut = RenderList(_fruit, p => p.Add(l => l.ShowPagination, true).Add(l => l.PageSize, 2));

        cut.Render(p => p.Add(l => l.PageIndex, 2));

        Names(cut).Should().Equal("Elder");
        JSInterop.Invocations.Single(i => i.Identifier == "NTComponents.updateGridUri").Arguments[0].Should().Be("http://localhost/?ntl-page=3");
    }

    [Fact]
    public void ReRenderingTheSamePageIndex_KeepsTheUsersPaging() {
        var cut = RenderList(_fruit, p => p.Add(l => l.ShowPagination, true).Add(l => l.PageSize, 2));
        cut.Find("a[aria-label='Next page']").Click();

        cut.Render(p => p.Add(l => l.PageIndex, 0));

        Names(cut).Should().Equal("Cherry", "Date");
    }

    [Fact]
    public void QueryParameterPrefix_NamesTheParameterAndBlankPrefixFallsBackToPage() {
        var prefixed = RenderList(_fruit, p => p.Add(l => l.ShowPagination, true).Add(l => l.PageSize, 2).Add(l => l.QueryParameterPrefix, "fruit"));
        var blank = RenderList(_fruit, p => p.Add(l => l.ShowPagination, true).Add(l => l.PageSize, 2).Add(l => l.QueryParameterPrefix, " "));

        prefixed.Instance.QueryParameters.Keys.Should().Equal("fruit-page");
        prefixed.Find("a[aria-label='Next page']").GetAttribute("href").Should().Contain("fruit-page=2");
        blank.Instance.QueryParameters.Keys.Should().Equal("page");
        blank.Find("a[aria-label='Next page']").GetAttribute("href").Should().Contain("?page=2");
    }

    [Fact]
    public void SingleSelection_SelectsRaisesEventsAndKeepsSelectionOnReclick() {
        var selected = new List<Fruit?>();
        var clicked = new List<Fruit>();
        var cut = RenderList(_fruit, p => p
            .Add(l => l.SelectionMode, NTViewSelectionMode.Single)
            .Add(l => l.SelectedItemChanged, EventCallback.Factory.Create<Fruit?>(this, selected.Add))
            .Add(l => l.OnItemClicked, EventCallback.Factory.Create<Fruit>(this, clicked.Add)));

        cut.FindAll("li.nt-list-item")[1].Click();
        cut.FindAll("li.nt-list-item")[1].Click();
        cut.FindAll("li.nt-list-item")[2].Click();

        selected.Should().Equal(_fruit[1], _fruit[2]);
        clicked.Should().Equal(_fruit[1], _fruit[1], _fruit[2]);
        cut.FindAll("li.nt-list-item").Select(li => li.GetAttribute("aria-selected")).Should().Equal("false", "false", "true", "false", "false");
    }

    [Fact]
    public void MultipleSelection_TogglesItemsAndReportsTheNewCollectionEachTime() {
        var changes = new List<Fruit[]>();
        var cut = RenderList(_fruit, p => p
            .Add(l => l.SelectionMode, NTViewSelectionMode.Multiple)
            .Add(l => l.SelectedItemsChanged, EventCallback.Factory.Create<IReadOnlyCollection<Fruit>>(this, items => changes.Add(items.ToArray()))));

        cut.FindAll("li.nt-list-item")[0].Click();
        cut.FindAll("li.nt-list-item")[2].Click();
        cut.FindAll("li.nt-list-item")[0].Click();

        changes.Should().HaveCount(3);
        changes[0].Should().Equal(_fruit[0]);
        changes[1].Should().Equal(_fruit[0], _fruit[2]);
        changes[2].Should().Equal(new[] { _fruit[2] });
        cut.FindAll("li.nt-list-item").Select(li => li.GetAttribute("aria-selected")).Should().Equal("false", "false", "true", "false", "false");
    }

    [Fact]
    public void ItemKey_KeepsSelectionAcrossRecreatedItems() {
        var cut = RenderList(_fruit, p => p
            .Add(l => l.SelectionMode, NTViewSelectionMode.Single)
            .Add(l => l.ItemKey, fruit => fruit.Name)
            .Add(l => l.SelectedItem, new Fruit("Banana")));

        cut.FindAll("li.nt-list-item").Select(li => li.GetAttribute("aria-selected")).Should().Equal("false", "true", "false", "false", "false");
    }

    [Fact]
    public void DisabledItem_CannotBeActivatedOrFocusedAndRaisesNothing() {
        var raised = 0;
        var cut = RenderList(_fruit, p => p
            .Add(l => l.SelectionMode, NTViewSelectionMode.Multiple)
            .Add(l => l.ItemDisabled, fruit => fruit.Name == "Banana")
            .Add(l => l.SelectedItemsChanged, EventCallback.Factory.Create<IReadOnlyCollection<Fruit>>(this, _ => raised++))
            .Add(l => l.OnItemClicked, EventCallback.Factory.Create<Fruit>(this, _ => raised++)));

        var disabled = cut.FindAll("li.nt-list-item")[1];

        disabled.GetAttribute("aria-disabled").Should().Be("true");
        disabled.HasAttribute("tabindex").Should().BeFalse();
        disabled.ClassList.Should().NotContain("nt-list-item-interactive");
        FluentActions.Invoking(() => disabled.Click()).Should().Throw<MissingEventHandlerException>();
        raised.Should().Be(0);
    }

    [Fact]
    public void OnItemClickedWithoutSelection_MakesItemsActionsWithTheFirstAsTheTabStop() {
        var clicked = new List<Fruit>();
        var cut = RenderList(_fruit, p => p.Add(l => l.OnItemClicked, EventCallback.Factory.Create<Fruit>(this, clicked.Add)));

        cut.FindAll("li.nt-list-item").Select(li => li.GetAttribute("tabindex")).Should().Equal("0", "-1", "-1", "-1", "-1");
        cut.FindAll("li.nt-list-item")[3].Click();

        clicked.Should().Equal(_fruit[3]);
    }

    [Fact]
    public void SingleSelection_TabStopFollowsTheSelectedItem() {
        var cut = RenderList(_fruit, p => p.Add(l => l.SelectionMode, NTViewSelectionMode.Single).Add(l => l.SelectedItem, _fruit[2]));

        cut.FindAll("li.nt-list-item").Select(li => li.GetAttribute("tabindex")).Should().Equal("-1", "-1", "0", "-1", "-1");
    }

    [Fact]
    public void ItemHref_RendersLinkAndNoClickHandlerAndDisabledItemsLoseTheLink() {
        var cut = RenderList(_fruit, p => p
            .Add(l => l.ItemHref, fruit => "/fruit/" + fruit.Name)
            .Add(l => l.ItemDisabled, fruit => fruit.Name == "Date")
            .Add(l => l.OnItemClicked, EventCallback.Factory.Create<Fruit>(this, _ => { })));

        var items = cut.FindAll("li.nt-list-item");
        var link = items[0].QuerySelector("a.nt-list-item-link")!;
        link.GetAttribute("href").Should().Be("/fruit/Apple");
        link.QuerySelector(".ctx")!.TextContent.Should().Be("Apple|0|False|False");
        items[0].HasAttribute("tabindex").Should().BeFalse("the link itself is the focus stop");
        FluentActions.Invoking(() => items[0].Click()).Should().Throw<MissingEventHandlerException>();
        items[3].QuerySelector("a").Should().BeNull();
    }

    [Fact]
    public void AllowReorder_RendersHandlesHelpTextAnnouncementAndSkipsDisabledItems() {
        var cut = RenderList(_fruit, p => p
            .Add(l => l.AllowReorder, true)
            .Add(l => l.ItemDisabled, fruit => fruit.Name == "Apple"));

        var list = cut.Find("nt-list-view");
        list.GetAttribute("data-reorder").Should().Be("true");
        list.GetAttribute("data-announcement").Should().Be("Moved to position {0} of {1}.");
        list.GetAttribute("data-count").Should().Be("5");
        cut.FindAll("[data-nt-view-drag-handle]").Should().HaveCount(5);
        cut.FindAll("li.nt-list-item > .nt-list-item-body + .nt-list-view-drag-handle").Should().HaveCount(5, "the list draws the handle after any item content, free-form or not");
        cut.Find("div.nt-list-view-live").GetAttribute("aria-live").Should().Be("polite");
        var help = cut.Find("span[hidden]");
        var items = cut.FindAll("li.nt-list-item");
        items[0].HasAttribute("aria-describedby").Should().BeFalse();
        items[1].GetAttribute("aria-describedby").Should().Be(help.Id);
        help.TextContent.Should().Be("Press Alt and the up or down arrow to move this item.");
        items.Select(li => li.GetAttribute("data-nt-view-index")).Should().Equal("0", "1", "2", "3", "4");
    }

    [Fact]
    public void WithoutAllowReorder_RendersNoReorderAffordances() {
        var cut = RenderList(_fruit);

        cut.Find("nt-list-view").HasAttribute("data-reorder").Should().BeFalse();
        cut.Find("nt-list-view").HasAttribute("data-announcement").Should().BeFalse();
        cut.FindAll("[data-nt-view-drag-handle]").Should().BeEmpty();
        cut.FindAll("div.nt-list-view-live").Should().BeEmpty();
    }

    [Fact]
    public void ReorderInputName_RendersHiddenInputsWithKeysInDisplayOrder() {
        var cut = RenderList(_fruit, p => p.Add(l => l.ReorderInputName, "order").Add(l => l.ItemKey, fruit => fruit.Name.ToUpperInvariant()));

        var inputs = cut.FindAll("li.nt-list-item input[type=hidden]");
        inputs.Select(i => i.GetAttribute("name")).Should().OnlyContain(name => name == "order");
        inputs.Select(i => i.GetAttribute("value")).Should().Equal("APPLE", "BANANA", "CHERRY", "DATE", "ELDER");
    }

    [Fact]
    public async Task MoveItemAsync_RaisesOnItemMovedThenReloadsInTheNewOrder() {
        var data = _fruit.ToList();
        var moves = new List<NTViewItemMovedEventArgs<Fruit>>();
        var cut = RenderList(data, p => p
            .Add(l => l.AllowReorder, true)
            .Add(l => l.OnItemMoved, EventCallback.Factory.Create<NTViewItemMovedEventArgs<Fruit>>(this, e => {
                moves.Add(e);
                e.ApplyTo(data);
            })));

        await cut.InvokeAsync(() => cut.Instance.MoveItemAsync(1, 3));

        moves.Should().Equal(new NTViewItemMovedEventArgs<Fruit>(_fruit[1], 1, 3));
        Names(cut).Should().Equal("Apple", "Cherry", "Date", "Banana", "Elder");
        cut.FindAll("li.nt-list-item .ctx").Select(span => span.TextContent).Should().Contain("Banana|3|False|False");
    }

    [Fact]
    public async Task MoveItemAsync_OnLaterPage_UsesAbsoluteIndices() {
        var moves = new List<NTViewItemMovedEventArgs<Fruit>>();
        var cut = RenderList(_fruit, p => p
            .Add(l => l.AllowReorder, true)
            .Add(l => l.ShowPagination, true)
            .Add(l => l.PageSize, 2)
            .Add(l => l.PageIndex, 1)
            .Add(l => l.OnItemMoved, EventCallback.Factory.Create<NTViewItemMovedEventArgs<Fruit>>(this, moves.Add)));

        await cut.InvokeAsync(() => cut.Instance.MoveItemAsync(3, 0));

        moves.Should().Equal(new NTViewItemMovedEventArgs<Fruit>(_fruit[3], 3, 0));
    }

    [Theory]
    [InlineData(true, 2, 2, "same position")]
    [InlineData(true, 1, -1, "negative target")]
    [InlineData(true, 1, 5, "target past the last item")]
    [InlineData(true, 9, 0, "unknown source")]
    [InlineData(true, 0, 2, "disabled source")]
    [InlineData(false, 1, 3, "reordering off")]
    public async Task MoveItemAsync_IgnoresInvalidMoves(bool allowReorder, int from, int to, string reason) {
        var moves = new List<NTViewItemMovedEventArgs<Fruit>>();
        var cut = RenderList(_fruit, p => p
            .Add(l => l.AllowReorder, allowReorder)
            .Add(l => l.ItemDisabled, fruit => fruit.Name == "Apple")
            .Add(l => l.OnItemMoved, EventCallback.Factory.Create<NTViewItemMovedEventArgs<Fruit>>(this, moves.Add)));

        await cut.InvokeAsync(() => cut.Instance.MoveItemAsync(from, to));

        moves.Should().BeEmpty(reason);
        Names(cut).Should().Equal("Apple", "Banana", "Cherry", "Date", "Elder");
    }

    [Fact]
    public void ItemsAndItemsProviderTogether_ThrowsConfigurationError() {
        FluentActions.Invoking(() => RenderList(_fruit, p => p.Add(l => l.ItemsProvider, _ => ValueTask.FromResult(new NTItemsProviderResult<Fruit>([], 0)))))
            .Should().Throw<InvalidOperationException>().WithMessage("*either Items or ItemsProvider*");
    }

    [Fact]
    public void VirtualizeWithPagination_ThrowsConfigurationError() {
        FluentActions.Invoking(() => RenderList(_fruit, p => p.Add(l => l.Virtualize, true).Add(l => l.ShowPagination, true)))
            .Should().Throw<InvalidOperationException>().WithMessage("*Virtualize*ShowPagination*");
    }

    [Fact]
    public void Virtualize_PassesTheVirtualizationSettingsToTheVirtualizer() {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = RenderList(_fruit, p => p.Add(l => l.Virtualize, true).Add(l => l.VirtualizationScrollDebounceMilliseconds, 0).Add(l => l.VirtualizationOverscanCount, 7));

        var virtualizer = cut.FindComponent<NTVirtualize<Fruit>>().Instance;
        virtualizer.ScrollDebounceMilliseconds.Should().Be(0);
        virtualizer.OverscanCount.Should().Be(7);
    }

    [Theory]
    [InlineData(NTViewSelectionMode.Single, "radio_button_checked", "radio_button_unchecked")]
    [InlineData(NTViewSelectionMode.Multiple, "check_box", "check_box_outline_blank")]
    public void SelectableList_DrawsTheSelectionControlInTheItemContentTrailingSlot(NTViewSelectionMode mode, string selectedIcon, string unselectedIcon) {
        var cut = RenderList(_fruit.Take(3), p => p.Add(l => l.SelectionMode, mode).Add(l => l.AriaLabel, "Fruit"), _slotTemplate);
        string[] Icons() => cut.FindAll("li.nt-list-item").Select(li => li.QuerySelector(".nt-list-item-content > .nt-list-item-trailing > .nt-list-view-selection-control")!.TextContent.Trim()).ToArray();

        Icons().Should().Equal(unselectedIcon, unselectedIcon, unselectedIcon);
        cut.FindAll("li.nt-list-item")[1].Click();

        Icons().Should().Equal(unselectedIcon, selectedIcon, unselectedIcon);
    }

    [Fact]
    public void ShowSelectionControlFalse_LeavesTheTrailingSlotToTheItem() {
        RenderFragment<NTViewItemContext<Fruit>> template = context => builder => {
            builder.OpenComponent<NTListItemContent>(0);
            builder.AddComponentParameter(1, nameof(NTListItemContent.Headline), context.Item.Name);
            builder.AddComponentParameter(2, nameof(NTListItemContent.TrailingText), "ripe");
            builder.CloseComponent();
        };

        var cut = RenderList(_fruit, p => p.Add(l => l.SelectionMode, NTViewSelectionMode.Single).Add(l => l.ShowSelectionControl, false), template);

        cut.FindAll(".nt-list-view-selection-control").Should().BeEmpty();
        cut.FindAll(".nt-list-item-trailing-text").Should().HaveCount(_fruit.Length);
    }

    [Fact]
    public void SelectableList_WithTrailingItemContent_Throws() {
        RenderFragment<NTViewItemContext<Fruit>> template = context => builder => {
            builder.OpenComponent<NTListItemContent>(0);
            builder.AddComponentParameter(1, nameof(NTListItemContent.Headline), context.Item.Name);
            builder.AddComponentParameter(2, nameof(NTListItemContent.TrailingText), "ripe");
            builder.CloseComponent();
        };

        var render = () => RenderList(_fruit, p => p.Add(l => l.SelectionMode, NTViewSelectionMode.Multiple), template);

        render.Should().Throw<InvalidOperationException>().WithMessage("*selection control*");
    }

    [Fact]
    public void SelectableList_WithCustomContent_DrawsNoControlOfItsOwn() {
        var cut = RenderList(_fruit, p => p.Add(l => l.SelectionMode, NTViewSelectionMode.Single));

        cut.FindAll(".nt-list-view-selection-control").Should().BeEmpty("custom content shows selection from its context");
    }

    [Fact]
    public void WithoutChildContent_ThrowsConfigurationError() {
        FluentActions.Invoking(() => Render<NTListView<Fruit>>(p => p.Add(l => l.Items, _fruit)))
            .Should().Throw<InvalidOperationException>().WithMessage("*requires ChildContent*");
    }

    [Fact]
    public void ItemsProvider_ReceivesPageStartAndCountAndSuppliesTheTotal() {
        var requests = new List<(int Start, int? Count)>();
        var totals = new List<int>();
        var cut = RenderList(null, p => p
            .Add(l => l.ShowPagination, true)
            .Add(l => l.PageSize, 2)
            .Add(l => l.PageIndex, 1)
            .Add(l => l.TotalItemCountChanged, EventCallback.Factory.Create<int>(this, totals.Add))
            .Add(l => l.ItemsProvider, request => {
                requests.Add((request.StartIndex, request.Count));
                return ValueTask.FromResult(new NTItemsProviderResult<Fruit>(_fruit.Skip(request.StartIndex).Take(request.Count ?? int.MaxValue).ToArray(), _fruit.Length));
            }));

        requests.Should().Equal((2, 2));
        totals.Should().Equal(5);
        Names(cut).Should().Equal("Cherry", "Date");
        cut.Find("a[aria-current='page']").TextContent.Should().Be("2");
    }

    [Fact]
    public void ItemsProviderWithoutPagination_AsksForEverythingFromTheStart() {
        var requests = new List<(int Start, int? Count)>();

        var cut = RenderList(null, p => p.Add(l => l.ItemsProvider, request => {
            requests.Add((request.StartIndex, request.Count));
            return ValueTask.FromResult(new NTItemsProviderResult<Fruit>(_fruit, _fruit.Length));
        }));

        requests.Should().Equal((0, (int?)null));
        Names(cut).Should().HaveCount(5);
    }

    [Fact]
    public async Task RefreshAsync_ReloadsMutatedItemsAndCanResetToTheFirstPage() {
        var data = _fruit.ToList();
        var reported = new List<int>();
        var cut = RenderList(data, p => p
            .Add(l => l.ShowPagination, true)
            .Add(l => l.PageSize, 2)
            .Add(l => l.PageIndexChanged, EventCallback.Factory.Create<int>(this, reported.Add)));
        cut.Find("a[aria-label='Next page']").Click();
        data[2] = new Fruit("Coconut");

        await cut.InvokeAsync(() => cut.Instance.RefreshAsync());
        Names(cut).Should().Equal("Coconut", "Date");

        await cut.InvokeAsync(() => cut.Instance.RefreshAsync(resetToFirstPage: true));
        Names(cut).Should().Equal("Apple", "Banana");
        reported.Should().Equal(1, 0);
        JSInterop.Invocations.Last(i => i.Identifier == "NTComponents.updateGridUri").Arguments[0].Should().Be("http://localhost/?ntl-page=1");
    }

    [Fact]
    public async Task RefreshAsync_WhenTheTotalShrinksPastThePage_MovesToTheLastPage() {
        var data = _fruit.ToList();
        var cut = RenderList(data, p => p.Add(l => l.ShowPagination, true).Add(l => l.PageSize, 2).Add(l => l.PageIndex, 2));
        Names(cut).Should().Equal("Elder");

        data.RemoveRange(3, 2);
        await cut.InvokeAsync(() => cut.Instance.RefreshAsync());

        Names(cut).Should().Equal("Cherry");
        cut.Find("a[aria-current='page']").TextContent.Should().Be("2");
    }

    [Fact]
    public async Task NewerRefresh_CancelsThePendingLoadAndKeepsTheNewerResult() {
        var pending = new List<(TaskCompletionSource<NTItemsProviderResult<Fruit>> Source, CancellationToken Token)>();
        var cut = RenderList(null, p => p.Add(l => l.ItemsProvider, request => {
            var source = new TaskCompletionSource<NTItemsProviderResult<Fruit>>();
            pending.Add((source, request.CancellationToken));
            return new ValueTask<NTItemsProviderResult<Fruit>>(source.Task);
        }));
        pending.Should().HaveCount(1);

        var refresh = cut.InvokeAsync(() => cut.Instance.RefreshAsync());
        pending.Should().HaveCount(2);
        pending[0].Token.IsCancellationRequested.Should().BeTrue("a newer refresh owns the rendered state");
        pending[1].Token.IsCancellationRequested.Should().BeFalse();
        pending[1].Source.SetResult(new NTItemsProviderResult<Fruit>([_fruit[4]], 1));
        await refresh;
        pending[0].Source.SetCanceled(new CancellationToken(true));

        Names(cut).Should().Equal("Elder");
    }

    [Fact]
    public async Task Disposing_CancelsAPendingLoad() {
        CancellationToken token = default;
        var source = new TaskCompletionSource<NTItemsProviderResult<Fruit>>();
        var cut = RenderList(null, p => p.Add(l => l.ItemsProvider, request => {
            token = request.CancellationToken;
            return new ValueTask<NTItemsProviderResult<Fruit>>(source.Task);
        }));
        token.IsCancellationRequested.Should().BeFalse();

        await DisposeComponentsAsync();

        token.IsCancellationRequested.Should().BeTrue();
        source.SetCanceled(new CancellationToken(true));
    }

    [Fact]
    public async Task RefreshAsync_AfterDisposal_DoesNotReload() {
        var loads = 0;
        var cut = RenderList(null, p => p.Add(l => l.ItemsProvider, _ => {
            loads++;
            return ValueTask.FromResult(new NTItemsProviderResult<Fruit>(_fruit, _fruit.Length));
        }));
        var list = cut.Instance;
        await DisposeComponentsAsync();

        await list.RefreshAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

        loads.Should().Be(1);
    }

    [Fact]
    public void ApplyTo_MovesTheItemWithinTheListAndIgnoresOutOfRangeMoves() {
        var items = new List<string> { "a", "b", "c", "d" };

        new NTViewItemMovedEventArgs<string>("b", 1, 3).ApplyTo(items);
        items.Should().Equal("a", "c", "d", "b");

        new NTViewItemMovedEventArgs<string>("b", 3, 0).ApplyTo(items);
        items.Should().Equal("b", "a", "c", "d");

        new NTViewItemMovedEventArgs<string>("x", 1, 9).ApplyTo(items);
        new NTViewItemMovedEventArgs<string>("x", -1, 2).ApplyTo(items);
        new NTViewItemMovedEventArgs<string>("x", 2, 2).ApplyTo(items);
        items.Should().Equal("b", "a", "c", "d");
        FluentActions.Invoking(() => new NTViewItemMovedEventArgs<string>("x", 0, 1).ApplyTo(null!)).Should().Throw<ArgumentNullException>();
    }
}
