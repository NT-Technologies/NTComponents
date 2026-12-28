using Microsoft.AspNetCore.Components;
using NTComponents.CodeDocumentation;
using NTComponents.Core;
using System.Globalization;

namespace NTComponents;

/// <summary>
/// Page navigation shared by <see cref="NTDataGrid{TItem}" /> and <see cref="NTListView{TItem}" />: first, previous, numbered, next, and last
/// page links, a page dropdown below the large breakpoint, and an optional page-size picker.
/// </summary>
/// <remarks>
/// Every link points at <see cref="PageHrefTemplate" />, so paging works in static SSR. Interactively, clicks raise
/// <see cref="PageIndexChanged" /> instead of navigating; the owner moves to the page and sets <see cref="PageIndex" />.
/// </remarks>
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.ProgressivelyEnhanced,
    CompatibilitySummary = "Renders page links in static SSR and raises page and page-size changes interactively.",
    CompatibilityDetails = "Static SSR renders links built from PageHrefTemplate, a page dropdown that navigates through a small script, and page-size links when PageSizeHref is set (otherwise the page size as text). Interactive rendering handles clicks and selections in .NET.")]
public partial class NTPagination {
    // The page dropdown renders at every width (CSS shows it below the large breakpoint), so very large page counts fall back to text.
    private const int _maxPageJumpOptions = 1_000;
    private const int _visiblePageCount = 5;

    /// <summary>The placeholder in <see cref="PageHrefTemplate" /> that is replaced with a one-based page number.</summary>
    public const string PagePlaceholder = "{page}";

    private string _pageHrefTemplate = PagePlaceholder;
    private int[] _pageSizeOptions = [];

    /// <summary>Gets or sets the current zero-based page index.</summary>
    [Parameter]
    public int PageIndex { get; set; }

    /// <summary>Invoked with the zero-based page index the user picked.</summary>
    [Parameter]
    public EventCallback<int> PageIndexChanged { get; set; }

    /// <summary>Gets or sets the total number of items across all pages.</summary>
    [Parameter]
    public int TotalItemCount { get; set; }

    /// <summary>Gets or sets the number of items on a page.</summary>
    [Parameter]
    public int PageSize { get; set; } = 10;

    /// <summary>Invoked with the page size the user picked.</summary>
    [Parameter]
    public EventCallback<int> PageSizeChanged { get; set; }

    /// <summary>Gets or sets the page sizes to offer. The current <see cref="PageSize" /> is always offered. Leave empty to hide the page-size picker.</summary>
    [Parameter]
    public IReadOnlyCollection<int>? PageSizeOptions { get; set; }

    /// <summary>Gets or sets the URL of a page, with <see cref="PagePlaceholder" /> where the one-based page number goes.</summary>
    /// <remarks>
    /// The placeholder may be URL-escaped, so <c>Navigation.GetUriWithQueryParameter("page", NTPagination.PagePlaceholder)</c>
    /// builds a template that keeps the rest of the current URL.
    /// </remarks>
    [Parameter, EditorRequired]
    public string PageHrefTemplate { get; set; } = PagePlaceholder;

    /// <summary>Gets or sets a builder for page-size links. When set, static SSR renders page-size links instead of the page size as text.</summary>
    [Parameter]
    public Func<int, string>? PageSizeHref { get; set; }

    /// <summary>Gets or sets the navigation label.</summary>
    [Parameter]
    public string AriaLabel { get; set; } = "Pagination";

    /// <summary>Gets or sets the page-size picker label.</summary>
    [Parameter]
    public string PageSizeLabel { get; set; } = "Rows per page";

    /// <inheritdoc />
    public override string? ElementClass => CssClassBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddClass("nt-pagination")
        .Build();

    /// <inheritdoc />
    public override string? ElementStyle => CssStyleBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .Build();

    private bool IsConnected => ConnectionState == NTConnectionState.Connected;

    private int CurrentPageIndex => Math.Max(0, PageIndex);

    private int CurrentPageSize => Math.Max(1, PageSize);

    private int PageCount => Math.Max(1, (int)Math.Ceiling(TotalItemCount / (double)CurrentPageSize));

    private bool CanGoToPreviousPage => CurrentPageIndex > 0;

    private bool CanGoToNextPage => CurrentPageIndex < PageCount - 1;

    // Interactive clicks are handled in .NET; without the opt-out, enhanced navigation also follows the link.
    private string? EnhanceNav => IsConnected ? "false" : null;

    // Static SSR has no .NET event handling, so the page dropdown navigates through an inline handler there instead.
    private object PageJumpOnChange => IsConnected
        ? EventCallback.Factory.Create<ChangeEventArgs>(this, JumpToPageAsync)
        : "window.NTComponents?.jumpToPage(this)";

    /// <inheritdoc />
    protected override void OnParametersSet() {
        base.OnParametersSet();
        _pageHrefTemplate = PageHrefTemplate.Replace(Uri.EscapeDataString(PagePlaceholder), PagePlaceholder, StringComparison.OrdinalIgnoreCase);
        _pageSizeOptions = PageSizeOptions is { Count: > 0 } ? [.. PageSizeOptions.Where(option => option > 0).Append(CurrentPageSize).Distinct().Order()] : [];
    }

    private string BuildPageHref(int pageIndex) =>
        _pageHrefTemplate.Replace(PagePlaceholder, (Math.Clamp(pageIndex, 0, PageCount - 1) + 1).ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

    private Task GoToPageAsync(int pageIndex) {
        var nextPageIndex = Math.Clamp(pageIndex, 0, PageCount - 1);
        return nextPageIndex == CurrentPageIndex ? Task.CompletedTask : PageIndexChanged.InvokeAsync(nextPageIndex);
    }

    private Task JumpToPageAsync(ChangeEventArgs args) =>
        int.TryParse(Convert.ToString(args.Value, CultureInfo.InvariantCulture), out var page) ? GoToPageAsync(page - 1) : Task.CompletedTask;

    private Task ChangePageSizeAsync(ChangeEventArgs args) =>
        int.TryParse(Convert.ToString(args.Value, CultureInfo.InvariantCulture), out var pageSize) && pageSize > 0 ? PageSizeChanged.InvokeAsync(pageSize) : Task.CompletedTask;

    private IEnumerable<int> GetVisiblePageIndices() {
        var pagesToShow = Math.Min(_visiblePageCount, PageCount);
        return Enumerable.Range(Math.Clamp(CurrentPageIndex - pagesToShow / 2, 0, PageCount - pagesToShow), pagesToShow);
    }

    private static string GetButtonClass(bool disabled, bool currentPage, string? roleClass = null) => CssClassBuilder.Create("pagination-btn")
        .AddClass(roleClass, roleClass is not null)
        .AddClass("current-page", currentPage)
        .AddClass("nt-disabled", disabled)
        .Build();
}
