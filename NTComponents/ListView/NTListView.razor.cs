using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using NTComponents.CodeDocumentation;
using NTComponents.Core;
using NTComponents.Virtualization;

namespace NTComponents;

/// <summary>A Material 3 list for direct, provider, paginated, and virtualized data whose items are rendered by <c>ChildContent</c>.</summary>
/// <remarks>
/// <para>
/// The list renders each item's container, state layer, selection, focus, and drag handle; <c>ChildContent</c> renders what
/// is inside it. Use <see cref="NTListItemContent" /> there for the Material 3 leading, content, and trailing slots.
/// </para>
/// <para>
/// A virtualized list caps its scroll area at <see cref="VirtualizationInitialItemCount" /> items by default. Set
/// <c>FullHeight</c> and give the list a parent with a bounded height to fill a page layout instead.
/// </para>
/// </remarks>
[CascadingTypeParameter(nameof(TItem))]
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.ProgressivelyEnhanced,
    CompatibilitySummary = "Renders list items, link items, and paging links in static SSR; its page script adds keyboard navigation and drag-and-drop reordering without interactivity.",
    CompatibilityDetails = "Static SSR emits the current page of items, query-link paging, and ItemHref links. The page script moves focus with the arrow keys and reorders items in the page, raising an ntlistitemmove DOM event and keeping ReorderInputName hidden inputs in the new order for form posts. Selection, OnItemClicked, OnItemMoved, and Virtualize require an interactive render mode.")]
public partial class NTListView<TItem> {
    private const int _maxIndexedItems = 1_000;
    private readonly List<TItem> _loadedItems = [];
    private CancellationTokenSource? _refreshCancellation;
    private NTVirtualize<TItem>? _virtualizer;
    private (IEnumerable<TItem>? Items, NTViewItemsProvider<TItem>? Provider, int PageSize, bool Paginated, bool Virtualized)? _previousParameters;
    private int? _appliedPageIndex;
    private int? _appliedPageSize;
    private int _currentPageSize;
    private int _currentPageIndex;
    private int _virtualizeVersion;

    /// <summary>Gets or sets the Material 3 list style.</summary>
    [Parameter]
    public NTListViewAppearance Appearance { get; set; }

    /// <summary>Gets or sets whether inset dividers separate items. Applies to the standard style; segmented lists separate items with gaps.</summary>
    [Parameter]
    public bool ShowDividers { get; set; }

    /// <summary>Gets or sets the reorder instructions read by screen readers on reorderable items.</summary>
    [Parameter]
    public string ReorderInstructions { get; set; } = "Press Alt and the up or down arrow to move this item.";

    /// <summary>Gets or sets whether pagination controls are shown.</summary>
    [Parameter]
    public bool ShowPagination { get; set; }

    /// <summary>Gets or sets the current zero-based page index.</summary>
    /// <remarks>
    /// On the first render, a page in the URL wins over this value. After that, a change from the parent wins over the URL and is
    /// written to it, while rendering the same value again leaves the user's paging alone.
    /// </remarks>
    [Parameter]
    public int PageIndex { get; set; }

    /// <summary>Invoked when the page changes.</summary>
    [Parameter]
    public EventCallback<int> PageIndexChanged { get; set; }

    /// <summary>Gets or sets the starting number of items on a page. The user can pick another size from <see cref="PageSizeOptions" />.</summary>
    [Parameter]
    public int PageSize { get; set; } = 10;

    /// <summary>Invoked when the user picks a page size.</summary>
    [Parameter]
    public EventCallback<int> PageSizeChanged { get; set; }

    /// <summary>Gets or sets the page sizes the user can pick. <see cref="PageSize" /> is always offered. Set an empty list to hide the picker.</summary>
    [Parameter]
    public IReadOnlyCollection<int> PageSizeOptions { get; set; } = [10, 25, 50];

    /// <summary>Gets or sets the prefix that separates this list's page query parameter from other components. Defaults to <c>ntl</c>, giving <c>ntl-page</c>.</summary>
    [Parameter]
    public string QueryParameterPrefix { get; set; } = "ntl";

    /// <summary>Gets or sets the pagination navigation label.</summary>
    [Parameter]
    public string PaginationAriaLabel { get; set; } = "List pagination";

    /// <summary>Gets or sets whether items are rendered through virtualization. Cannot be combined with <see cref="ShowPagination" />.</summary>
    [Parameter]
    public bool Virtualize { get; set; }

    /// <summary>Gets or sets the approximate virtualized item height in pixels, without the segmented gap. Material 3 items are 56, 72, or 88.</summary>
    [Parameter]
    public float VirtualizationItemSize { get; set; } = 56;

    /// <summary>Gets or sets whether virtualization measures item heights, for lists whose items differ in height.</summary>
    [Parameter]
    public bool VirtualizationMeasureItemSize { get; set; }

    /// <summary>Gets or sets the number of extra virtualized items requested around the visible range.</summary>
    [Parameter]
    public int VirtualizationOverscanCount { get; set; } = 3;

    /// <summary>Gets or sets how long, in milliseconds, scrolling must settle before virtualized items that are not cached are requested. Set to 0 to request on every window change.</summary>
    [Parameter]
    public int VirtualizationScrollDebounceMilliseconds { get; set; } = 500;

    /// <summary>Gets or sets the first request size, and the default height cap in items, of a virtualized list.</summary>
    [Parameter]
    public int VirtualizationInitialItemCount { get; set; } = 20;

    [Inject]
    private NavigationManager _navManager { get; set; } = default!;

    /// <inheritdoc />
    public override string? JsModulePath => "./_content/NTComponents/ListView/NTListView.razor.js";

    /// <inheritdoc />
    public override string? ElementClass => CssClassBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddClass("nt-list-view")
        .AddClass("nt-list-view-segmented", Appearance == NTListViewAppearance.Segmented)
        .AddClass("nt-list-view-dividers", ShowDividers && Appearance == NTListViewAppearance.Standard)
        .AddClass("nt-list-view-virtualized", Virtualize)
        .AddClass("nt-list-view-full-height", FullHeight)
        .Build();

    /// <inheritdoc />
    public override string? ElementStyle => CssStyleBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .Build();

    /// <summary>The list's page query parameter, for pages that build URLs for themselves. A new dictionary is returned on each read.</summary>
    public IReadOnlyDictionary<string, object?> QueryParameters => new Dictionary<string, object?> {
        [PageQueryName] = ShowPagination ? _currentPageIndex + 1 : null
    };

    private int StartingPageSize => PageSize > 0 ? PageSize : 10;

    private int CurrentPageSize => Math.Max(1, _currentPageSize);

    private int PageCount => Math.Max(1, (int)Math.Ceiling(TotalItemCount / (double)CurrentPageSize));

    private int FirstShownIndex => ShowPagination ? _currentPageIndex * CurrentPageSize : 0;

    private int LastShownIndex => ShowPagination ? Math.Min(FirstShownIndex + CurrentPageSize, TotalItemCount) - 1 : TotalItemCount - 1;

    private string PageQueryName => string.IsNullOrWhiteSpace(QueryParameterPrefix) ? "page" : $"{QueryParameterPrefix}-page";

    private float ResolvedItemSize => Math.Max(1, VirtualizationItemSize) + (Appearance == NTListViewAppearance.Segmented ? 2 : 0);

    private string? ScrollStyle => Virtualize && !FullHeight ? $"max-height: {(Math.Max(1, VirtualizationInitialItemCount) * ResolvedItemSize).ToString(CultureInfo.InvariantCulture)}px;" : null;

    /// <summary>Reloads the items. Pass <see langword="true" /> to move a paginated list to its first page first, for example after a filter changes.</summary>
    public Task RefreshAsync(bool resetToFirstPage = false, CancellationToken cancellationToken = default) => DisposalStarted ? Task.CompletedTask : InvokeAsync(async () => {
        cancellationToken.ThrowIfCancellationRequested();
        var uriUpdate = Task.CompletedTask;
        if (resetToFirstPage && ShowPagination && _currentPageIndex > 0) {
            _currentPageIndex = 0;
            uriUpdate = UpdateBrowserUriAsync();
            await PageIndexChanged.InvokeAsync(0);
        }

        if (!Virtualize) {
            await RefreshDataAsync(cancellationToken);
        }
        else if (_virtualizer is not null) {
            await _virtualizer.RefreshDataAsync(cancellationToken);
        }

        await uriUpdate;
        if (!DisposalStarted) {
            StateHasChanged();
        }
    });

    /// <summary>Scrolls a virtualized list to a zero-based item. Requires an interactive rendered virtualizer.</summary>
    public Task ScrollToItemAsync(int index, CancellationToken cancellationToken = default) => Virtualize && _virtualizer is not null
        ? _virtualizer.ScrollToItemAsync(index, cancellationToken)
        : throw new InvalidOperationException("Scrolling requires a rendered virtualized list.");

    /// <summary>Called by the page script when the user drops or keyboard-moves an item.</summary>
    [JSInvokable]
    public Task MoveItemAsync(int fromIndex, int toIndex) => InvokeAsync(async () => {
        if (await RaiseItemMovedAsync(fromIndex, toIndex)) {
            await RefreshAsync();
        }
    });

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync() {
        await base.OnParametersSetAsync();
        if (Virtualize && ShowPagination) {
            throw new InvalidOperationException($"{nameof(NTListView<TItem>)} does not support using {nameof(Virtualize)} and {nameof(ShowPagination)} together.");
        }

        var pageIndexChanged = false;
        if (_appliedPageIndex is null) {
            _currentPageIndex = ShowPagination && TryReadQueryPage(out var queryPage) ? queryPage : Math.Max(0, PageIndex);
        }
        else if (_appliedPageIndex != PageIndex && Math.Max(0, PageIndex) != _currentPageIndex) {
            _currentPageIndex = Math.Max(0, PageIndex);
            pageIndexChanged = ShowPagination;
        }
        _appliedPageIndex = PageIndex;

        // Apply PageSize only when it changes, so a parent that doesn't bind it can't undo the user's pick by rendering again.
        if (_appliedPageSize != PageSize) {
            _appliedPageSize = PageSize;
            _currentPageSize = StartingPageSize;
        }

        if (CaptureParametersChanged() || pageIndexChanged) {
            if (Virtualize) {
                ClearIndices();
                _virtualizeVersion++;
            }
            else {
                await RefreshDataAsync();
            }
        }

        if (pageIndexChanged) {
            await UpdateBrowserUriAsync();
        }
    }

    // Only parent inputs belong here; the list changes its own page. The first call (null snapshot) always reports a change.
    private bool CaptureParametersChanged() {
        var previous = _previousParameters;
        _previousParameters = (Items, ItemsProvider, PageSize, ShowPagination, Virtualize);
        return previous is not { } p
            || !ReferenceEquals(Items, p.Items)
            || ItemsProvider != p.Provider
            || (PageSize, ShowPagination, Virtualize) != (p.PageSize, p.Paginated, p.Virtualized);
    }

    private async Task RefreshDataAsync(CancellationToken cancellationToken = default) {
        using var refreshCancellation = CancellationTokenSource.CreateLinkedTokenSource(ComponentCancellation.Token, cancellationToken);
        var previousRefreshCancellation = _refreshCancellation;
        _refreshCancellation = refreshCancellation;
        try {
            previousRefreshCancellation?.Cancel();
            var startIndex = FirstShownIndex;
            var result = await ResolveItemsAsync(startIndex, ShowPagination ? CurrentPageSize : null, refreshCancellation.Token);
            refreshCancellation.Token.ThrowIfCancellationRequested();
            _loadedItems.Clear();
            _loadedItems.AddRange(result.Items);
            ClearIndices();
            RegisterIndices(startIndex, _loadedItems);
            await SetTotalItemCountAsync(result.TotalItemCount);
            // A smaller total, such as after a filter or delete, can leave the list past its last page.
            if (ShowPagination && _currentPageIndex >= PageCount) {
                await GoToPageAsync(PageCount - 1);
            }
        }
        catch (OperationCanceledException) when (!ReferenceEquals(_refreshCancellation, refreshCancellation) || DisposalStarted) {
            // A newer refresh, or disposal, owns the rendered state.
        }
        finally {
            if (ReferenceEquals(_refreshCancellation, refreshCancellation)) {
                _refreshCancellation = null;
            }
        }
    }

    private async ValueTask<NTVirtualizeItemsProviderResult<TItem>> ProvideVirtualizedItemsAsync(NTVirtualizeItemsProviderRequest<TItem> request) {
        var result = await ResolveItemsAsync(request.StartIndex, request.Count > 0 ? request.Count : VirtualizationInitialItemCount, request.CancellationToken);
        request.CancellationToken.ThrowIfCancellationRequested();
        if (DisposalStarted) {
            return new NTVirtualizeItemsProviderResult<TItem>([], 0);
        }

        TrimIndices(request.StartIndex, result.Items.Count);
        RegisterIndices(request.StartIndex, result.Items);
        var totalChanged = TotalItemCount != Math.Max(0, result.TotalItemCount);
        await SetTotalItemCountAsync(result.TotalItemCount);
        if (totalChanged && !DisposalStarted) {
            // The first and last item shapes and the reorder bounds depend on the total.
            await InvokeAsync(StateHasChanged);
        }
        return new NTVirtualizeItemsProviderResult<TItem>(result.Items, result.TotalItemCount);
    }

    private async Task GoToPageAsync(int pageIndex) {
        var nextPageIndex = Math.Clamp(pageIndex, 0, PageCount - 1);
        if (ShowPagination && nextPageIndex != _currentPageIndex) {
            _currentPageIndex = nextPageIndex;
            var uriUpdate = UpdateBrowserUriAsync();
            await PageIndexChanged.InvokeAsync(nextPageIndex);
            await RefreshDataAsync();
            await uriUpdate;
        }
    }

    private async Task ChangePageSizeAsync(int pageSize) {
        _currentPageSize = pageSize;
        _currentPageIndex = 0;
        var uriUpdate = UpdateBrowserUriAsync();
        await PageSizeChanged.InvokeAsync(pageSize);
        await PageIndexChanged.InvokeAsync(0);
        await RefreshDataAsync();
        await uriUpdate;
    }

    // Replaces only this list's query key, without a Blazor navigation, so the page and other components are not re-rendered.
    private async Task UpdateBrowserUriAsync() {
        if (RendererInfo.IsInteractive && !DisposalStarted) {
            try {
                await JSRuntime.InvokeVoidAsync("NTComponents.updateGridUri", _navManager.GetUriWithQueryParameter(PageQueryName, _currentPageIndex + 1), new[] { PageQueryName });
            }
            catch (JSDisconnectedException) {
                // The circuit is gone; there is no address bar to update.
            }
        }
    }

    private bool TryReadQueryPage(out int pageIndex) {
        foreach (var part in new Uri(_navManager.Uri).Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)) {
            var pair = part.Split('=', 2);
            if (pair.Length == 2
                && string.Equals(Uri.UnescapeDataString(pair[0]), PageQueryName, StringComparison.OrdinalIgnoreCase)
                && int.TryParse(Uri.UnescapeDataString(pair[1]), NumberStyles.Integer, CultureInfo.InvariantCulture, out var page)) {
                pageIndex = Math.Max(1, page) - 1;
                return true;
            }
        }

        pageIndex = 0;
        return false;
    }

    private string PageHrefTemplate => _navManager.GetUriWithQueryParameter(PageQueryName, NTPagination.PagePlaceholder);

    // Virtualized lists drop the indices farthest from the requested window so long scrolls don't grow them without bound.
    private void TrimIndices(int startIndex, int count) {
        if (ItemByIndex.Count + count <= _maxIndexedItems) {
            return;
        }

        var low = startIndex - _maxIndexedItems / 2;
        var high = startIndex + count + _maxIndexedItems / 2;
        foreach (var (index, item) in ItemByIndex.ToArray()) {
            if (index < low || index >= high) {
                ItemByIndex.Remove(index);
                var key = GetKey(item);
                if (IndexByKey.TryGetValue(key, out var mapped) && mapped == index) {
                    IndexByKey.Remove(key);
                }
            }
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing) {
        // Blazor disposes through DisposeAsync, which passes false, so pending loads are cancelled either way.
        _refreshCancellation = null;
        base.Dispose(disposing);
    }
}

