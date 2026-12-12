using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using NTComponents.CodeDocumentation;
using NTComponents.Core;

namespace NTComponents;

/// <summary>A Material 3 card grid for direct or provider data that loads more items as the user scrolls.</summary>
/// <remarks>
/// <para>
/// Each item is a card; <c>ChildContent</c> renders what is inside it. Use <see cref="NTGridItemContent" /> there for the Material 3
/// media, headline, subhead, supporting text, and action slots. The grid adds a column whenever another <see cref="MinItemWidth" /> fits.
/// </para>
/// <para>
/// The grid loads <see cref="InitialItemCount" /> items first. Its page script then measures the columns and rows that fit and asks for
/// enough items to fill the visible rows and keep <see cref="PrefetchRowCount" /> rows ready below them, completing the last row, and keeps
/// doing so as the user scrolls. The scroll bar is hidden: the edges fade while there is more to scroll to, and a back-to-top button
/// appears once the grid is scrolled.
/// </para>
/// <para>
/// The grid scrolls inside itself, so it needs a bounded height: set <c>FullHeight</c> and give it a parent with a bounded height, or
/// it caps itself at the viewport height.
/// </para>
/// </remarks>
[CascadingTypeParameter(nameof(TItem))]
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.ProgressivelyEnhanced,
    CompatibilitySummary = "Renders the first items, item links, and a Show more link in static SSR; its page script adds keyboard navigation, reordering, scroll fades, and the back-to-top button without interactivity.",
    CompatibilityDetails = "Static SSR renders InitialItemCount items, or the count in the page's query, and a Show more link that loads the next batch and scrolls to its first item. The page script moves focus with the arrow keys, reorders items in the page with an ntlistitemmove DOM event, fades the scroll edges, and scrolls back to the top. Loading more as the user scrolls, selection, OnItemClicked, and OnItemMoved require an interactive render mode.")]
public partial class NTGridView<TItem> {
    private const int _maxBatchSize = 500;
    private const int _maxQueryCount = 2_000;
    private readonly List<TItem> _loadedItems = [];
    private CancellationTokenSource? _loadCancellation;
    private (IEnumerable<TItem>? Items, NTViewItemsProvider<TItem>? Provider)? _previousSource;
    private bool _loading;
    private int _resetVersion;

    /// <summary>Gets or sets how the grid arranges its cards: in even rows, or in columns that keep each card's own height.</summary>
    [Parameter]
    public NTGridViewLayout Layout { get; set; } = NTGridViewLayout.Standard;

    /// <summary>Gets or sets the Material 3 card style of the items. Keep one style across a grid.</summary>
    [Parameter]
    public NTCardVariant CardVariant { get; set; } = NTCardVariant.Filled;

    /// <summary>Gets or sets the narrowest a card may get before the grid drops a column, as a CSS length.</summary>
    /// <remarks>Choose the narrowest width at which the card content still works. Smaller values give denser grids.</remarks>
    [Parameter]
    public string MinItemWidth { get; set; } = "240px";

    /// <summary>Gets or sets how many items load first, and how many more each static SSR Show more link adds.</summary>
    [Parameter]
    public int InitialItemCount { get; set; } = 24;

    /// <summary>Gets or sets how many rows below the visible ones are kept loaded. More items load when the user scrolls within this many rows of the end.</summary>
    [Parameter]
    public int PrefetchRowCount { get; set; } = 3;

    /// <summary>Gets or sets the reorder instructions read by screen readers on reorderable items.</summary>
    [Parameter]
    public string ReorderInstructions { get; set; } = "Press Alt and an arrow key to move this item.";

    /// <summary>Gets or sets the prefix that separates this grid's query parameter and item ids from other components. Defaults to <c>ntg</c>, giving <c>ntg-count</c>.</summary>
    [Parameter]
    public string QueryParameterPrefix { get; set; } = "ntg";

    /// <summary>Gets or sets the label of the link that loads more items in static SSR.</summary>
    [Parameter]
    public string ShowMoreText { get; set; } = "Show more";

    /// <summary>Gets or sets the accessible name of the back-to-top button.</summary>
    [Parameter]
    public string BackToTopLabel { get; set; } = "Back to top";

    /// <summary>Gets or sets the accessible name of the loading indicator shown while more items load.</summary>
    [Parameter]
    public string LoadingLabel { get; set; } = "Loading more items";

    [Inject]
    private NavigationManager _navManager { get; set; } = default!;

    /// <inheritdoc />
    public override string? JsModulePath => "./_content/NTComponents/GridView/NTGridView.razor.js";

    /// <inheritdoc />
    public override string? ElementClass => CssClassBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddClass("nt-grid-view")
        .AddClass(CardVariant switch {
            NTCardVariant.Elevated => "nt-grid-view-elevated",
            NTCardVariant.Outlined => "nt-grid-view-outlined",
            _ => "nt-grid-view-filled"
        })
        .AddClass("nt-grid-view-masonry", Layout == NTGridViewLayout.Masonry)
        .AddClass("nt-grid-view-full-height", FullHeight)
        .Build();

    /// <inheritdoc />
    public override string? ElementStyle => CssStyleBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddVariable("nt-grid-view-min-item-width", MinItemWidth, !string.IsNullOrWhiteSpace(MinItemWidth))
        .Build();

    private bool HasMore => _loadedItems.Count < TotalItemCount;

    private int InitialCount => Math.Clamp(InitialItemCount, 1, _maxBatchSize);

    private string Prefix => string.IsNullOrWhiteSpace(QueryParameterPrefix) ? "grid" : QueryParameterPrefix;

    private string CountQueryName => $"{Prefix}-count";

    // The fragment scrolls the next page to the first new item, in the grid and in the page.
    private string ShowMoreHref => $"{_navManager.GetUriWithQueryParameter(CountQueryName, Math.Min(_loadedItems.Count + InitialCount, _maxQueryCount))}#{ItemId(_loadedItems.Count)}";

    private string ItemId(int index) => $"{Prefix}-item-{index.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>Reloads the loaded items. Pass <see langword="true" /> to start again from the first items and scroll to the top, for example after a filter changes.</summary>
    public Task RefreshAsync(bool resetToStart = false, CancellationToken cancellationToken = default) => DisposalStarted ? Task.CompletedTask : InvokeAsync(async () => {
        cancellationToken.ThrowIfCancellationRequested();
        if (resetToStart) {
            _resetVersion++;
        }
        await LoadAsync(0, resetToStart ? InitialCount : Math.Max(_loadedItems.Count, InitialCount), replace: true, cancellationToken);
        if (!DisposalStarted) {
            StateHasChanged();
        }
    });

    /// <summary>Called by the page script with the number of items that fills the rows it measured.</summary>
    [JSInvokable]
    public Task LoadMoreAsync(int count) => InvokeAsync(async () => {
        if (DisposalStarted || _loadCancellation is not null || !HasMore) {
            return;
        }

        _loading = true;
        StateHasChanged();
        await LoadAsync(_loadedItems.Count, Math.Clamp(count, 1, _maxBatchSize), replace: false);
        if (!DisposalStarted) {
            StateHasChanged();
        }
    });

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
        var source = (Items, ItemsProvider);
        if (_previousSource is { } previous && ReferenceEquals(previous.Items, source.Items) && previous.Provider == source.ItemsProvider) {
            return;
        }

        // The first load honors a count in the URL; a new source reloads as many items as are shown, so the scroll position holds.
        var count = _previousSource is null && TryReadQueryCount(out var queryCount) ? queryCount : Math.Max(_loadedItems.Count, InitialCount);
        _previousSource = source;
        await LoadAsync(0, count, replace: true);
    }

    private async Task LoadAsync(int startIndex, int count, bool replace, CancellationToken cancellationToken = default) {
        using var loadCancellation = CancellationTokenSource.CreateLinkedTokenSource(ComponentCancellation.Token, cancellationToken);
        var previousLoadCancellation = _loadCancellation;
        _loadCancellation = loadCancellation;
        try {
            previousLoadCancellation?.Cancel();
            _loading = true;
            var result = await ResolveItemsAsync(startIndex, count, loadCancellation.Token);
            loadCancellation.Token.ThrowIfCancellationRequested();
            if (replace) {
                _loadedItems.Clear();
                ClearIndices();
            }
            RegisterIndices(_loadedItems.Count, result.Items);
            _loadedItems.AddRange(result.Items);
            await SetTotalItemCountAsync(result.TotalItemCount);
        }
        catch (OperationCanceledException) when (!ReferenceEquals(_loadCancellation, loadCancellation) || DisposalStarted) {
            // A newer load, or disposal, owns the rendered state.
        }
        finally {
            if (ReferenceEquals(_loadCancellation, loadCancellation)) {
                _loadCancellation = null;
                _loading = false;
            }
        }
    }

    private bool TryReadQueryCount(out int count) {
        foreach (var part in new Uri(_navManager.Uri).Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)) {
            var pair = part.Split('=', 2);
            if (pair.Length == 2
                && string.Equals(Uri.UnescapeDataString(pair[0]), CountQueryName, StringComparison.OrdinalIgnoreCase)
                && int.TryParse(Uri.UnescapeDataString(pair[1]), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)) {
                count = Math.Clamp(value, 1, _maxQueryCount);
                return true;
            }
        }

        count = 0;
        return false;
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing) {
        _loadCancellation = null;
        base.Dispose(disposing);
    }
}
