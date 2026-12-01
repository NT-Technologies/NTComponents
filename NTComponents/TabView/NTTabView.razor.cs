using System.ComponentModel;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using NTComponents.Core;

using NTComponents.CodeDocumentation;
namespace NTComponents;

/// <summary>
///     Material 3 tab view that renders static tab markup and enhances selection, query-string activation, keyboard behavior, and active-indicator placement with TypeScript.
/// </summary>
/// <remarks>
///     <para>
///         Use <see cref="NTTabView" /> to organize related content panes as peer destinations. The initial HTML remains usable during static SSR, and the browser module progressively enhances the
///         rendered markup without requiring Blazor event handlers.
///     </para>
///     <para>
///         Set <see cref="Name" /> to give the tab view a stable query-string key. For example, <c>Name="details"</c> lets <c>?details=history</c> select the tab whose
///         <see cref="NTTab.Value" /> is <c>history</c>. Use <see cref="QueryParameterName" /> when the URL key should differ from the rendered name.
///     </para>
/// </remarks>
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.SsrCompatible,
    CompatibilitySummary = "Renders tab markup and handles selection with its page script.",
    CompatibilityDetails = "Static SSR emits the tablist and initially selected panel. The page script adds tab switching, query-string updates, keyboard behavior, and active-indicator placement without an interactive render mode; only SelectTabAsync needs an interactive render mode.")]
[StreamRendering(false)]
public partial class NTTabView {
    /// <summary>
    ///     Gets the isolated JavaScript module path for <see cref="NTTabView" />.
    /// </summary>
    public const string JsModulePathValue = "./_content/NTComponents/TabView/NTTabView.razor.js";

    private static readonly RenderFragment _registrationGate = builder => {
        builder.OpenComponent<NTTabViewRegistrationGate>(0);
        builder.CloseComponent();
    };
    internal readonly List<NTTab> _tabs = [];

    private readonly Dictionary<NTTab, int> _tabIndexes = [];
    private readonly List<NTTab> _orderedTabs = [];
    private bool _initialRegistrationComplete;
    private Task? _registrationCompletionTask;
    private int _renderSequence;
    private NTTab? _selectedTab;
    private bool _selectedTabResolved;

    private string? ResolvedQueryParameterName => QueryParameterName ?? Name;

    private string UpdateQueryAttribute => UpdateQueryString ? "true" : "false";

    internal string ResolvedElementId => Id ?? ElementId ?? ComponentIdentifier;

    internal IReadOnlyList<NTTab> OrderedTabs => _orderedTabs;

    internal int GetTabIndex(NTTab tab) => _tabIndexes.GetValueOrDefault(tab, 0);

    internal int GetNextRenderSequence() => _renderSequence++;

    internal void ResetRenderSequence() {
        _renderSequence = 0;
        _selectedTabResolved = false;
    }

    internal void SetTabSequence(NTTab tab, int sequence, bool headerMetadataChanged) {
        var sequenceChanged = tab.ResolvedSequence != sequence;
        if (!sequenceChanged && !headerMetadataChanged) {
            return;
        }

        if (sequenceChanged) {
            tab.ResolvedSequence = sequence;
            RefreshTabOrder();
        }

        if (_initialRegistrationComplete && _tabs.Contains(tab)) {
            _ = InvokeAsync(StateHasChanged);
        }
    }

    [Inject]
    private NavigationManager NavigationManager { get; set; } = default!;

    /// <inheritdoc />
    public override string? JsModulePath => JsModulePathValue;

    /// <summary>
    ///     Selects an enabled tab by its value after the component has rendered interactively.
    /// </summary>
    /// <remarks>
    ///     Call through a component reference from an event handler once the JavaScript module has loaded. Uses the same panel, indicator, and
    ///     query-string behavior as clicking a tab, without moving keyboard focus. Does not change <see cref="SelectedValue" />.
    /// </remarks>
    /// <param name="value">The tab value to select, matched case-insensitively.</param>
    /// <param name="cancellationToken">Cancels the JavaScript interop call.</param>
    /// <returns>Whether a matching enabled tab was found and selected.</returns>
    /// <exception cref="InvalidOperationException">The component's JavaScript module is not ready, or the component has been disposed.</exception>
    public async ValueTask<bool> SelectTabAsync(string value, CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (!RendererInfo.IsInteractive || !TryGetInteropReferences(out var module, out _)) {
            throw new InvalidOperationException($"{nameof(NTTabView)} cannot select a tab from .NET until it has rendered interactively.");
        }

        return await module.InvokeAsync<bool>("selectTabByValue", cancellationToken, Element, value);
    }

    /// <summary>
    ///     Gets or sets the accessible label for the tab list.
    /// </summary>
    [Parameter]
    public string AriaLabel { get; set; } = "Tabs";

    /// <summary>
    ///     Gets or sets the child tabs rendered inside the tab view.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    ///     Gets or sets the tab view element id. This is an alias for component-style usage; the base component element id remains supported.
    /// </summary>
    [Parameter]
    public string? Id { get; set; }

    /// <inheritdoc />
    public override string? ElementClass => CssClassBuilder.Create("nt-tab-view")
        .AddClass("nt-tab-view-secondary", Variant == NTTabViewVariant.Secondary)
        .AddClass("nt-tab-view-compact", Compact)
        .AddClass("nt-tab-view-full-width", FullWidth)
        .AddClass("nt-tab-view-align-center", TabAlignment == NTTabViewTabAlignment.Center)
        .AddClass("nt-tab-view-align-end", TabAlignment == NTTabViewTabAlignment.End)
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .Build();

    /// <inheritdoc />
    public override string? ElementStyle => CssStyleBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddVariable("nt-tab-view-indicator-color", ActiveIndicatorColor)
        .AddVariable("nt-tab-view-tab-gap", TabGap!, !string.IsNullOrWhiteSpace(TabGap))
        .Build();

    /// <summary>
    ///     Gets or sets the tab view name used as the default query-string parameter key and rendered name attribute.
    /// </summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the query-string parameter used to activate a tab by value. Defaults to <see cref="Name" />.
    /// </summary>
    [Parameter]
    public string? QueryParameterName { get; set; }

    /// <summary>
    ///     Gets or sets whether user tab selection writes the selected tab value back to the URL query string.
    /// </summary>
    [Parameter]
    public bool UpdateQueryString { get; set; } = true;

    /// <summary>
    ///     Gets or sets the initially selected tab value before query-string enhancement runs.
    /// </summary>
    [Parameter]
    public string? SelectedValue { get; set; }

    /// <summary>
    ///     Gets or sets the tab view variant.
    /// </summary>
    [Parameter]
    public NTTabViewVariant Variant { get; set; } = NTTabViewVariant.Primary;

    /// <summary>
    ///     Gets or sets whether tabs stretch evenly across the available width instead of sizing to content and scrolling when needed.
    /// </summary>
    [Parameter]
    public bool FullWidth { get; set; }

    /// <summary>
    ///     Gets or sets how non-full-width tab items align inside the tab list when there is extra horizontal space.
    /// </summary>
    [Parameter]
    public NTTabViewTabAlignment TabAlignment { get; set; } = NTTabViewTabAlignment.Start;

    /// <summary>
    ///     Gets or sets whether the tab items use a reduced-height compact layout.
    /// </summary>
    [Parameter]
    public bool Compact { get; set; }

    /// <summary>
    ///     Gets or sets the horizontal gap between tab items. Use any valid CSS length, such as <c>8px</c>, <c>0.5rem</c>, or <c>var(--space-2)</c>.
    /// </summary>
    [Parameter]
    public string? TabGap { get; set; }

    /// <summary>
    ///     Gets or sets the active indicator color.
    /// </summary>
    [Parameter]
    public NTColor ActiveIndicatorColor { get; set; } = NTColor.Primary;

    internal void AddTab(NTTab tab) {
        if (!_tabs.Contains(tab)) {
            var restartInitialRegistration = _initialRegistrationComplete;
            if (restartInitialRegistration) {
                _initialRegistrationComplete = false;
            }

            _tabs.Add(tab);
            RefreshTabOrder();
            if (restartInitialRegistration) {
                _registrationCompletionTask = null;
                _ = WaitForInitialRegistrationAsync();
                _ = InvokeAsync(StateHasChanged);
            }
        }
    }

    internal void RemoveTab(NTTab tab) {
        if (_tabs.Remove(tab)) {
            RefreshTabOrder();
            if (_initialRegistrationComplete) {
                _ = InvokeAsync(StateHasChanged);
            }
        }
    }

    // Detached tabs stay registered, so their declaration order is kept and they return to the same position.
    internal void NotifyTabDetachedChanged() {
        if (_initialRegistrationComplete) {
            _ = InvokeAsync(StateHasChanged);
        }
    }

    internal bool IsInitiallySelected(NTTab tab) => ReferenceEquals(tab, GetInitiallySelectedTab());

    internal Task WaitForInitialRegistrationAsync() => _registrationCompletionTask ??= InvokeAsync(CompleteInitialRegistrationWhenStableAsync);

    // Resolved once per render pass so every tab header and panel shares one query-string parse; any structural change invalidates it.
    internal NTTab? GetInitiallySelectedTab() {
        if (!_selectedTabResolved) {
            var firstEnabledTab = OrderedTabs.FirstOrDefault(candidate => candidate.IsSelectable);
            var selectedValue = firstEnabledTab is null ? null : GetInitialSelectedValue();
            _selectedTab = !string.IsNullOrWhiteSpace(selectedValue)
                ? OrderedTabs.FirstOrDefault(tab => tab.IsSelectable && string.Equals(tab.ResolvedValue, selectedValue, StringComparison.OrdinalIgnoreCase)) ?? firstEnabledTab
                : firstEnabledTab;
            _selectedTabResolved = true;
        }

        return _selectedTab;
    }

    private string? GetInitialSelectedValue() => GetQuerySelectedValue() ?? SelectedValue;

    private string? GetQuerySelectedValue() {
        var parameterName = ResolvedQueryParameterName;
        if (string.IsNullOrWhiteSpace(parameterName) || NavigationManager is null) {
            return null;
        }

        return TryGetQueryValue(NavigationManager.Uri, parameterName, out var value) ? value : null;
    }

    private static bool TryGetQueryValue(string uri, string parameterName, out string? value) {
        value = null;

        var questionMarkIndex = uri.IndexOf('?', StringComparison.Ordinal);
        if (questionMarkIndex < 0 || questionMarkIndex == uri.Length - 1) {
            return false;
        }

        var fragmentIndex = uri.IndexOf('#', questionMarkIndex + 1);
        var query = fragmentIndex < 0 ? uri[(questionMarkIndex + 1)..] : uri[(questionMarkIndex + 1)..fragmentIndex];
        foreach (var segment in query.Split('&', StringSplitOptions.RemoveEmptyEntries)) {
            var equalsIndex = segment.IndexOf('=', StringComparison.Ordinal);
            var rawName = equalsIndex < 0 ? segment : segment[..equalsIndex];
            if (!string.Equals(DecodeQueryValue(rawName), parameterName, StringComparison.OrdinalIgnoreCase)) {
                continue;
            }

            var rawValue = equalsIndex < 0 ? string.Empty : segment[(equalsIndex + 1)..];
            value = DecodeQueryValue(rawValue);
            return !string.IsNullOrWhiteSpace(value);
        }

        return false;
    }

    private static string DecodeQueryValue(string value) => Uri.UnescapeDataString(value.Replace('+', ' '));

    private async Task CompleteInitialRegistrationWhenStableAsync() {
        var observedCount = -1;
        var stableTurns = 0;
        while (stableTurns < 2) {
            await Task.Yield();
            if (_tabs.Count == observedCount) {
                stableTurns++;
                continue;
            }

            observedCount = _tabs.Count;
            stableTurns = 0;
        }

        _initialRegistrationComplete = true;
        StateHasChanged();
    }

    internal void RefreshTabOrder() {
        _selectedTabResolved = false;
        _orderedTabs.Clear();
        _orderedTabs.AddRange(_tabs.OrderBy(tab => tab.ResolvedSequence));
        _tabIndexes.Clear();
        for (var index = 0; index < _orderedTabs.Count; index++) {
            _tabIndexes[_orderedTabs[index]] = index;
        }
    }

    // Constant per state combination, in the order the class builder emitted them (selected, disabled, with-icon).
    private static string BuildTabClass(NTTab tab, bool selected) => (selected, tab.Disabled, tab.Icon is not null) switch {
        (false, false, false) => "nt-tab-view-tab",
        (true, false, false) => "nt-tab-view-tab nt-tab-view-tab-selected",
        (false, true, false) => "nt-tab-view-tab nt-tab-view-tab-disabled",
        (true, true, false) => "nt-tab-view-tab nt-tab-view-tab-selected nt-tab-view-tab-disabled",
        (false, false, true) => "nt-tab-view-tab nt-tab-view-tab-with-icon",
        (true, false, true) => "nt-tab-view-tab nt-tab-view-tab-selected nt-tab-view-tab-with-icon",
        (false, true, true) => "nt-tab-view-tab nt-tab-view-tab-disabled nt-tab-view-tab-with-icon",
        (true, true, true) => "nt-tab-view-tab nt-tab-view-tab-selected nt-tab-view-tab-disabled nt-tab-view-tab-with-icon"
    };
}

/// <summary>
///     Coordinates initial child registration for <see cref="NTTabView" />.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.SsrCompatible,
    CompatibilitySummary = "Coordinates tab registration without rendering markup.",
    CompatibilityDetails = "Static SSR waits for child registration to stabilize. Interactive renderers schedule the same registration completion without blocking hydration.")]
internal sealed class NTTabViewRegistrationGate : ComponentBase {
    [CascadingParameter]
    private NTTabView _tabView { get; set; } = default!;

    /// <inheritdoc />
    protected override Task OnInitializedAsync() {
        var registrationTask = _tabView.WaitForInitialRegistrationAsync();
        return RendererInfo.IsInteractive ? Task.CompletedTask : registrationTask;
    }
}

/// <summary>
///     Material 3 tab view variants.
/// </summary>
public enum NTTabViewVariant {
    /// <summary>
    ///     Primary tabs for top-level app destinations or major content groups.
    /// </summary>
    Primary,

    /// <summary>
    ///     Secondary tabs for related content inside an existing content area.
    /// </summary>
    Secondary
}

/// <summary>
///     Horizontal alignment options for tab items inside an <see cref="NTTabView" />.
/// </summary>
public enum NTTabViewTabAlignment {
    /// <summary>
    ///     Aligns tabs to the inline start.
    /// </summary>
    Start,

    /// <summary>
    ///     Centers tabs when the tab list has extra horizontal space.
    /// </summary>
    Center,

    /// <summary>
    ///     Aligns tabs to the inline end when the tab list has extra horizontal space.
    /// </summary>
    End
}
