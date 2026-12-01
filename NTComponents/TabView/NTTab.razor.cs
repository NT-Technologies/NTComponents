using Microsoft.AspNetCore.Components;
using NTComponents.Core;
using NTComponents.Interfaces;

using NTComponents.CodeDocumentation;
namespace NTComponents;

/// <summary>
///     Content pane and header metadata for <see cref="NTTabView" />.
/// </summary>
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.SsrCompatible,
    CompatibilitySummary = "Renders a tab panel that the parent tab view's page script shows and hides.",
    CompatibilityDetails = "The selected panel content is present in the static response. Tab switching, query-string activation, and keyboard navigation come from the parent NTTabView page script, which needs no interactive render mode.")]
public partial class NTTab : INTBadgeable {
    private HeaderMetadata? _headerMetadata;
    private int _sequence;

    /// <summary>
    ///     Gets or sets the content rendered inside the tab panel.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    ///     Gets or sets whether the tab is disabled.
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <inheritdoc />
    public override string? ElementClass => CssClassBuilder.Create("nt-tab-view-panel")
        .AddClass("nt-tab-view-panel-selected", IsInitiallySelected)
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .Build();

    /// <inheritdoc />
    public override string? ElementStyle => CssStyleBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .Build();

    /// <summary>
    ///     Gets or sets optional accessible label text for icon-only or otherwise ambiguous tabs.
    /// </summary>
    [Parameter]
    public string? AccessibilityLabel { get; set; }

    /// <summary>
    ///     Gets or sets optional aria-label text for icon-only or otherwise ambiguous tabs.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <inheritdoc />
    [Parameter]
    public string? BadgeAriaLabel { get; set; }

    /// <inheritdoc />
    [Parameter]
    public string? BadgeContent { get; set; }

    /// <inheritdoc />
    /// <remarks>Primary tabs anchor the badge to the tab icon. Secondary and text-only tabs show it inline after the label.</remarks>
    [Parameter]
    public bool ShowBadge { get; set; }

    /// <summary>
    ///     Gets or sets optional menu items, such as <see cref="NTMenuButtonItem" />, shown when the tab header receives a context-menu gesture (right click, long press,
    ///     Shift+F10, or the context-menu key).
    /// </summary>
    /// <remarks>Context-menu invocation requires the browser module; the items run their callbacks only in interactive render modes.</remarks>
    [Parameter]
    public RenderFragment? HeaderContextMenu { get; set; }

    /// <summary>
    ///     Gets or sets optional tooltip content for the tab header.
    /// </summary>
    [Parameter]
    public RenderFragment? HeaderTooltip { get; set; }

    /// <summary>
    ///     Gets or sets the icon displayed above or beside the tab label.
    /// </summary>
    [Parameter]
    public NTIcon? Icon { get; set; }

    /// <summary>
    ///     Gets or sets the visible tab label.
    /// </summary>
    [Parameter, EditorRequired]
    public string Label { get; set; } = default!;

    /// <summary>
    ///     Gets or sets a stable value used by query-string activation and tab selection. Defaults to <see cref="ElementName" />, then a normalized <see cref="Label" />.
    /// </summary>
    [Parameter]
    public string? Value { get; set; }

    /// <inheritdoc />
    [Parameter]
    public string? ElementName { get; set; }

    [CascadingParameter]
    private protected NTTabView _context { get; set; } = default!;

    // Same result as NTBadge.GetDescribedBy(null, ...), without building the badge id when no badge is shown.
    internal string? AriaDescribedBy => ShowBadge && ResolvedAriaLabel is not null ? BadgeId : null;

    internal string BadgeId => $"{ResolvedTabId}-badge";

    /// <summary>
    ///     Gets the menu content rendered by the tab header context menu.
    /// </summary>
    internal virtual RenderFragment? HeaderMenuContent => HeaderContextMenu;

    /// <summary>
    ///     Gets whether the tab is currently shown outside the tab view, which removes its header and excludes it from selection while keeping its order.
    /// </summary>
    internal virtual bool IsDetached => false;

    internal bool IsSelectable => !Disabled && !IsDetached;

    internal bool IsInitiallySelected => _context.IsInitiallySelected(this);

    internal string? ResolvedAriaLabel => AriaLabel ?? AccessibilityLabel;

    internal string ResolvedPanelId => ElementId ?? $"{_context.ResolvedElementId}-panel-{ResolvedDomValue}-{ResolvedIndex}";

    internal int ResolvedSequence {
        get => _sequence;
        set => _sequence = value;
    }

    internal string ResolvedTabId => $"{_context.ResolvedElementId}-tab-{ResolvedDomValue}-{ResolvedIndex}";

    internal string ResolvedValue => !string.IsNullOrWhiteSpace(Value) ? Value : !string.IsNullOrWhiteSpace(ElementName) ? ElementName : NormalizeValue(Label);

    private string ResolvedDomValue => NormalizeValue(ResolvedValue);

    private string ResolvedIndex => Math.Max(0, _context.GetTabIndex(this)).ToString();

    /// <inheritdoc />
    public void Dispose() {
        _context?.RemoveTab(this);
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override void OnInitialized() {
        base.OnInitialized();
        if (_context is null) {
            throw new InvalidOperationException($"An {nameof(NTTab)} must be a child of {nameof(NTTabView)}.");
        }

        _context.AddTab(this);
    }

    /// <inheritdoc />
    protected override void OnParametersSet() {
        base.OnParametersSet();
        // Icon factories return mutable instances; compare their rendered values, not their identity.
        var iconMetadata = Icon is { } icon ? new IconMetadata(icon.Icon, icon.ElementClass, icon.ElementStyle, icon.ElementId, icon.ElementTitle, icon.Tooltip is not null) : (IconMetadata?)null;
        var headerMetadata = new HeaderMetadata(Disabled, AccessibilityLabel, AriaLabel, HeaderTooltip is not null, HeaderContextMenu is not null, IsDetached, iconMetadata, Label, Value, ElementName, ElementId, ShowBadge, BadgeContent, BadgeAriaLabel);
        var headerMetadataChanged = _headerMetadata is { } previousHeaderMetadata && previousHeaderMetadata != headerMetadata;
        _headerMetadata = headerMetadata;
        _context?.SetTabSequence(this, _context.GetNextRenderSequence(), headerMetadataChanged);
    }

    private static string NormalizeValue(string value) {
        var trimmed = value.AsSpan().Trim();
        Span<char> buffer = trimmed.Length <= 128 ? stackalloc char[trimmed.Length] : new char[trimmed.Length];
        var length = 0;
        foreach (var character in trimmed) {
            var lowered = char.ToLowerInvariant(character);
            if (char.IsLetterOrDigit(lowered)) {
                buffer[length++] = lowered;
            }
            else if (length > 0 && buffer[length - 1] != '-') {
                buffer[length++] = '-';
            }
        }

        if (length > 0 && buffer[length - 1] == '-') {
            length--;
        }

        return length == 0 ? "tab" : new string(buffer[..length]);
    }

    private readonly record struct IconMetadata(string Icon, string? Class, string? Style, string? Id, string? Title, bool HasTooltip);

    private readonly record struct HeaderMetadata(bool Disabled, string? AccessibilityLabel, string? AriaLabel, bool HasHeaderTooltip, bool HasHeaderContextMenu, bool IsDetached, IconMetadata? Icon, string Label, string? Value, string? ElementName, string? ElementId, bool ShowBadge, string? BadgeContent, string? BadgeAriaLabel);
}
