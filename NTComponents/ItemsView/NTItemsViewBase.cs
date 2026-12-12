using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using NTComponents.Core;

namespace NTComponents;

/// <summary>
/// The item source, selection, activation, and reordering shared by <see cref="NTListView{TItem}" /> and <see cref="NTGridView{TItem}" />.
/// </summary>
/// <typeparam name="TItem">The item type.</typeparam>
/// <typeparam name="TDerived">The view type, for its page script.</typeparam>
public abstract class NTItemsViewBase<TItem, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.NonPublicMethods)] TDerived> : NTPageScriptComponent<TDerived>
    where TItem : class
    where TDerived : ComponentBase {
    private readonly List<TItem> _selectedItems = [];
    private readonly HashSet<object> _selectedKeys = [];
    private TItem? _selectedItem;

    /// <summary>Item positions by key, for the items currently loaded.</summary>
    private protected readonly Dictionary<object, int> IndexByKey = [];

    /// <summary>Loaded items by position, for moves reported by the page script.</summary>
    private protected readonly Dictionary<int, TItem> ItemByIndex = [];

    /// <summary>Cancelled when the view is disposed.</summary>
    private protected readonly CancellationTokenSource ComponentCancellation = new();

    /// <summary>Gets or sets the direct item source. An <see cref="IQueryable{T}" /> that is not in memory is paged on its provider.</summary>
    [Parameter]
    public IEnumerable<TItem>? Items { get; set; }

    /// <summary>Gets or sets the provider item source.</summary>
    [Parameter]
    public NTViewItemsProvider<TItem>? ItemsProvider { get; set; }

    /// <summary>Gets or sets the content rendered inside each item's container. The context describes the item.</summary>
    [Parameter, EditorRequired]
    public RenderFragment<NTViewItemContext<TItem>> ChildContent { get; set; } = default!;

    /// <summary>Gets or sets a stable item key. Supply one when items are recreated between loads so selection and focus are kept.</summary>
    [Parameter]
    public Func<TItem, object>? ItemKey { get; set; }

    /// <summary>Gets or sets the message rendered when no items are available.</summary>
    [Parameter]
    public string EmptyText { get; set; } = "No items";

    /// <summary>Gets or sets the accessible name of the view. Selectable views should describe the selection, such as "Choose a color".</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Gets or sets how items are selected. Selectable views render as a listbox. Selection requires an interactive render mode.</summary>
    [Parameter]
    public NTViewSelectionMode SelectionMode { get; set; }

    /// <summary>Gets or sets the selected item when <see cref="SelectionMode" /> is <see cref="NTViewSelectionMode.Single" />.</summary>
    [Parameter]
    public TItem? SelectedItem { get; set; }

    /// <summary>Invoked when the user selects an item in a single-select view.</summary>
    [Parameter]
    public EventCallback<TItem?> SelectedItemChanged { get; set; }

    /// <summary>Gets or sets the selected items when <see cref="SelectionMode" /> is <see cref="NTViewSelectionMode.Multiple" />.</summary>
    [Parameter]
    public IReadOnlyCollection<TItem>? SelectedItems { get; set; }

    /// <summary>Invoked with a new collection when the user selects or clears an item in a multi-select view.</summary>
    [Parameter]
    public EventCallback<IReadOnlyCollection<TItem>> SelectedItemsChanged { get; set; }

    /// <summary>Gets or sets whether the item content component shows a checkbox or radio indicator in selectable items, so selection is not shown by color alone.</summary>
    /// <remarks>Custom item content should show its own indicator from <see cref="NTViewItemContext{TItem}.Selected" />.</remarks>
    [Parameter]
    public bool ShowSelectionControl { get; set; } = true;

    /// <summary>Invoked when an item is activated by a click, Enter, or Space. Makes each item a single action.</summary>
    [Parameter]
    public EventCallback<TItem> OnItemClicked { get; set; }

    /// <summary>Gets or sets a link for each item. An item with a link navigates when activated, which also works in static SSR.</summary>
    [Parameter]
    public Func<TItem, string?>? ItemHref { get; set; }

    /// <summary>Gets or sets which items are disabled. Disabled items cannot be activated, selected, or moved.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemDisabled { get; set; }

    /// <summary>Gets or sets whether items can be reordered by dragging their handle, or with Alt and the arrow keys.</summary>
    /// <remarks>
    /// Interactive views raise <see cref="OnItemMoved" /> and then reload their items, so the handler must save the new order.
    /// Static SSR views move the item in the page and raise a bubbling <c>ntlistitemmove</c> DOM event whose detail holds
    /// <c>fromIndex</c> and <c>toIndex</c>; call <c>preventDefault()</c> on it to keep the item in place.
    /// </remarks>
    [Parameter]
    public bool AllowReorder { get; set; }

    /// <summary>Invoked after the user moves an item. Save the new order, for example with <see cref="NTViewItemMovedEventArgs{TItem}.ApplyTo" />.</summary>
    [Parameter]
    public EventCallback<NTViewItemMovedEventArgs<TItem>> OnItemMoved { get; set; }

    /// <summary>Gets or sets the form field name of a hidden input rendered in each item with its key, so a form post receives the items in their current order.</summary>
    [Parameter]
    public string? ReorderInputName { get; set; }

    /// <summary>Gets or sets the announcement after a move. <c>{0}</c> is the new one-based position and <c>{1}</c> the item count.</summary>
    [Parameter]
    public string ReorderAnnouncement { get; set; } = "Moved to position {0} of {1}.";

    /// <summary>Invoked when the resolved total item count changes.</summary>
    [Parameter]
    public EventCallback<int> TotalItemCountChanged { get; set; }

    /// <summary>Gets or sets whether the view fills the block size of its parent and scrolls its items inside that space.</summary>
    [Parameter]
    public bool FullHeight { get; set; }

    /// <summary>The total number of items in the source.</summary>
    private protected int TotalItemCount { get; private set; }

    private protected bool IsSelectable => SelectionMode != NTViewSelectionMode.None;

    /// <summary>Whether Tab should land on the selected item rather than the first one.</summary>
    private protected bool HasSingleSelection => SelectionMode == NTViewSelectionMode.Single && _selectedItem is not null;

    private protected string ReorderHelpId => $"{ComponentIdentifier}-reorder-help";

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters) {
        // A supplied selection wins, like a controlled input; an unbound view keeps the user's selection.
        if (parameters.TryGetValue<TItem?>(nameof(SelectedItem), out var selectedItem)) {
            _selectedItem = selectedItem;
        }
        if (parameters.TryGetValue<IReadOnlyCollection<TItem>?>(nameof(SelectedItems), out var selectedItems)) {
            _selectedItems.Clear();
            _selectedItems.AddRange(selectedItems ?? []);
        }
        return base.SetParametersAsync(parameters);
    }

    /// <inheritdoc />
    protected override void OnParametersSet() {
        base.OnParametersSet();
        if (ChildContent is null) {
            throw new InvalidOperationException($"{GetType().Name.Split('`')[0]} requires {nameof(ChildContent)}.");
        }
        if (Items is not null && ItemsProvider is not null) {
            throw new InvalidOperationException($"{GetType().Name.Split('`')[0]} requires either {nameof(Items)} or {nameof(ItemsProvider)}, not both.");
        }

        _selectedKeys.Clear();
        foreach (var item in _selectedItems) {
            _selectedKeys.Add(GetKey(item));
        }
    }

    private protected async ValueTask<NTItemsProviderResult<TItem>> ResolveItemsAsync(int startIndex, int? count, CancellationToken cancellationToken) {
        startIndex = Math.Max(0, startIndex);
        if (ItemsProvider is not null) {
            return await ItemsProvider(new NTViewItemsProviderRequest { StartIndex = startIndex, Count = count, CancellationToken = cancellationToken });
        }

        // Queryables that are not in memory page on their provider; everything else pages the materialized sequence.
        if (Items is IQueryable<TItem> query && query.Provider is not EnumerableQuery<TItem>) {
            var page = query.Skip(startIndex);
            return new NTItemsProviderResult<TItem>((count is > 0 ? page.Take(count.Value) : page).ToArray(), query.Count());
        }

        var all = Items as IReadOnlyList<TItem> ?? Items?.ToArray() ?? [];
        var items = all.Skip(startIndex);
        return new NTItemsProviderResult<TItem>((count is > 0 ? items.Take(count.Value) : items).ToArray(), all.Count);
    }

    private protected async Task SetTotalItemCountAsync(int totalItemCount) {
        totalItemCount = Math.Max(0, totalItemCount);
        if (TotalItemCount != totalItemCount) {
            TotalItemCount = totalItemCount;
            await TotalItemCountChanged.InvokeAsync(totalItemCount);
        }
    }

    private protected object GetKey(TItem item) => ItemKey?.Invoke(item) ?? item;

    private protected bool IsDisabled(TItem item) => ItemDisabled?.Invoke(item) == true;

    private protected int GetIndex(TItem item) => IndexByKey.TryGetValue(GetKey(item), out var index) ? index : -1;

    private protected bool IsSelected(TItem item) => SelectionMode switch {
        NTViewSelectionMode.Single => _selectedItem is not null && Equals(GetKey(_selectedItem), GetKey(item)),
        NTViewSelectionMode.Multiple => _selectedKeys.Contains(GetKey(item)),
        _ => false
    };

    private protected async Task ActivateItemAsync(TItem item) {
        if (IsDisabled(item)) {
            return;
        }

        if (SelectionMode == NTViewSelectionMode.Single && !IsSelected(item)) {
            _selectedItem = item;
            await SelectedItemChanged.InvokeAsync(item);
        }
        else if (SelectionMode == NTViewSelectionMode.Multiple) {
            var key = GetKey(item);
            if (!_selectedKeys.Remove(key)) {
                _selectedKeys.Add(key);
                _selectedItems.Add(item);
            }
            else {
                _selectedItems.RemoveAll(selected => Equals(GetKey(selected), key));
            }
            await SelectedItemsChanged.InvokeAsync(_selectedItems.ToArray());
        }

        await OnItemClicked.InvokeAsync(item);
    }

    /// <summary>Raises <see cref="OnItemMoved" /> for a valid move reported by the page script. Returns whether it was raised.</summary>
    private protected async Task<bool> RaiseItemMovedAsync(int fromIndex, int toIndex) {
        if (!AllowReorder || DisposalStarted || fromIndex == toIndex || toIndex < 0 || toIndex >= TotalItemCount
            || !ItemByIndex.TryGetValue(fromIndex, out var item) || IsDisabled(item)) {
            return false;
        }

        await OnItemMoved.InvokeAsync(new NTViewItemMovedEventArgs<TItem>(item, fromIndex, toIndex));
        return true;
    }

    /// <summary>Wraps item content so the item content component can draw the selection control from the item's state.</summary>
    private protected RenderFragment RenderContent(NTViewItemContext<TItem> context) => IsSelectable && ShowSelectionControl
        ? builder => {
            builder.OpenComponent<CascadingValue<NTViewItemSelection>>(0);
            builder.AddComponentParameter(1, nameof(CascadingValue<NTViewItemSelection>.Value), new NTViewItemSelection(SelectionMode == NTViewSelectionMode.Multiple, context.Selected));
            builder.AddComponentParameter(2, nameof(CascadingValue<NTViewItemSelection>.ChildContent), ChildContent(context));
            builder.CloseComponent();
        }
        : ChildContent(context);

    private protected void RegisterIndices(int startIndex, IEnumerable<TItem> items) {
        var index = Math.Max(0, startIndex);
        foreach (var item in items) {
            IndexByKey[GetKey(item)] = index;
            ItemByIndex[index++] = item;
        }
    }

    private protected void ClearIndices() {
        IndexByKey.Clear();
        ItemByIndex.Clear();
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing) {
        // Blazor disposes through DisposeAsync, which passes false, so pending loads are cancelled either way.
        ComponentCancellation.Cancel();
        ComponentCancellation.Dispose();
        base.Dispose(disposing);
    }
}
