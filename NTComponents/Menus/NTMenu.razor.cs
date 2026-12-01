using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using NTComponents.Core;
using NTComponents.Interfaces;

using NTComponents.CodeDocumentation;
namespace NTComponents;

/// <summary>
///     Material 3 menu panel that can be anchored to a trigger element.
/// </summary>
/// <remarks>
///     <para>
///         Menus are temporary surfaces for related actions. Use the standard surface-based color mapping for routine action menus, and reserve stronger tertiary-based mappings for menus that need
///         prominent selection emphasis.
///     </para>
///     <para>When anchoring, assign the same CSS anchor name to the trigger with <c>anchor-name</c> and to this menu with <see cref="AnchorName" /> .</para>
///     <para>The smallest button-triggered menu uses a native popover target and matching anchor selector:</para>
///     <code>
/// &lt;NTButton ElementId="actions-button"
///           Label="Actions"
///           style="anchor-name: --actions-menu-anchor;"
///           popovertarget="actions-menu"
///           popovertargetaction="toggle" /&gt;
///
/// &lt;NTMenu ElementId="actions-menu"
///         AnchorName="--actions-menu-anchor"
///         AnchorSelector="#actions-button"
///         AriaLabel="Actions"&gt;
///     &lt;NTMenuButtonItem Label="Rename" /&gt;
/// &lt;/NTMenu&gt;
///     </code>
/// </remarks>
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.SsrCompatible,
    CompatibilitySummary = "Renders a native popover menu enhanced by the component's script.",
    CompatibilityDetails = "Static SSR emits the menu surface, popover attributes, and item markup. The component's script handles anchoring, submenu behavior, focus, and item-click closing.")]
public partial class NTMenu {

    /// <summary>
    ///     Gets or sets the CSS anchor name assigned to the trigger element.
    /// </summary>
    [Parameter]
    public string? AnchorName { get; set; }

    /// <summary>
    ///     Gets or sets a CSS selector for the element that opens and anchors the menu.
    /// </summary>
    [Parameter]
    public string? AnchorSelector { get; set; }

    /// <summary>
    ///     Gets or sets the visual density of the menu.
    /// </summary>
    /// <remarks>
    ///     Use <see cref="NTMenuAppearance.Standard" /> for touch-friendly menus and general application surfaces. Use <see cref="NTMenuAppearance.Compact" /> for dense desktop menus where actions
    ///     need to fit in less vertical space while remaining keyboard accessible.
    /// </remarks>
    [Parameter]
    public NTMenuAppearance Appearance { get; set; } = NTMenuAppearance.Standard;

    /// <summary>
    ///     Gets or sets the accessible label for the menu container.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string? AriaLabel { get; set; }

    /// <summary>
    ///     Gets or sets the menu content.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    ///     Gets or sets whether item clicks should close the owning popover menu.
    /// </summary>
    [Parameter]
    public bool CloseOnContentClick { get; set; } = true;

    /// <summary>
    ///     Gets or sets an optional override for the menu container color.
    /// </summary>
    [Parameter]
    public NTColor? ContainerColor { get; set; }

    /// <summary>
    ///     Gets or sets whether the menu and registered items are disabled.
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <inheritdoc />
    public override string? ElementClass => CssClassBuilder.Create("nt-menu")
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddElevation(Elevation)
        .AddClass("nt-menu-compact", Appearance == NTMenuAppearance.Compact)
        .AddClass("nt-menu-anchor-auto")
        .AddClass("nt-menu-anchor-end")
        .AddClass("nt-menu-placement-auto")
        .AddClass("nt-menu-placement-bottom")
        .AddClass("nt-menu-submenu", IsSubMenu)
        .Build();

    /// <inheritdoc />
    public override string? ElementStyle => CssStyleBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddStyle("position-anchor", AnchorName, !string.IsNullOrWhiteSpace(AnchorName))
        .AddVariable("nt-menu-container-color", ContainerColor.ToCssNTColorVariable(), ContainerColor.HasValue)
        .AddVariable("nt-menu-content-color", TextColor.ToCssNTColorVariable(), TextColor.HasValue)
        .AddVariable("nt-menu-selected-container-color", SelectedContainerColor.ToCssNTColorVariable(), SelectedContainerColor.HasValue)
        .AddVariable("nt-menu-selected-content-color", SelectedTextColor.ToCssNTColorVariable(), SelectedTextColor.HasValue)
        .Build();

    /// <summary>
    ///     Gets or sets the elevation level used by the floating menu surface.
    /// </summary>
    /// <remarks>
    ///     Material menus should read as temporary surfaces above the current UI. Keep the default medium elevation for most menus, lower it only when the surrounding surface is already elevated, and
    ///     increase it only when the menu needs stronger separation from dense or layered content.
    /// </remarks>
    [Parameter]
    public NTElevation Elevation { get; set; } = NTElevation.Medium;

    /// <summary>
    ///     Gets or sets whether this menu is a nested submenu.
    /// </summary>
    [Parameter]
    public bool IsSubMenu { get; set; }

    /// <inheritdoc />
    public override string? JsModulePath => "./_content/NTComponents/Menus/NTMenu.razor.js";

    /// <summary>
    ///     Gets or sets the native popover mode.
    /// </summary>
    [Parameter]
    public string Popover { get; set; } = "auto";

    /// <summary>
    ///     Gets or sets the menu role.
    /// </summary>
    [Parameter]
    public string Role { get; set; } = "menu";

    /// <summary>
    ///     Gets or sets an optional override for the selected menu item container color.
    /// </summary>
    [Parameter]
    public NTColor? SelectedContainerColor { get; set; }

    /// <summary>
    ///     Gets or sets an optional override for selected menu item text and icon color.
    /// </summary>
    [Parameter]
    public NTColor? SelectedTextColor { get; set; }

    /// <summary>
    ///     Gets or sets an optional override for the menu text and icon color.
    /// </summary>
    [Parameter]
    public NTColor? TextColor { get; set; }

    /// <summary>
    ///     Gets whether this menu has at least one actionable registered item.
    /// </summary>
    internal bool HasActionableMenuItems => _menuItems.Any(static item => item.IsActionable);

    /// <summary>
    ///     Gets whether this menu has registered menu items.
    /// </summary>
    internal bool HasRegisteredMenuItems => _menuItems.Count > 0;

    private string CloseOnContentClickAttribute => CloseOnContentClick ? "true" : "false";
    private string IsSubMenuAttribute => IsSubMenu ? "true" : "false";

    private static readonly RenderFragment ButtonRipple = NTRipple.RenderHost();
    private readonly List<INTMenuItem> _menuItems = [];

    internal static IEnumerable<KeyValuePair<string, object>>? GetMenuItemAdditionalAttributes(INTMenuItem item) {
        if (item.AdditionalAttributes is null) {
            return null;
        }

        return GetMenuItemAdditionalAttributesCore(item.AdditionalAttributes);
    }

    internal static bool TryGetAdditionalAttribute(INTMenuItem item, string name, out object? value) {
        value = null;

        if (item.AdditionalAttributes is null) {
            return false;
        }

        foreach (var attribute in item.AdditionalAttributes) {
            if (string.Equals(attribute.Key, name, StringComparison.OrdinalIgnoreCase)) {
                value = attribute.Value;
                return true;
            }
        }

        return false;
    }

    internal string? GetMenuAnchorItemHref(NTMenuAnchorItem item) => IsMenuItemDisabled(item) ? null : item.Href;

    internal string GetMenuDividerClass(NTMenuDividerItem item) {
        var additionalClass = GetMenuItemAdditionalClass(item);
        return additionalClass is not null
            ? CssClassBuilder.Create("nt-menu-divider").AddClass(additionalClass).AddClass("nt-menu-divider-inset", item.Inset).Build()
            : item.Inset ? "nt-menu-divider nt-menu-divider-inset" : "nt-menu-divider";
    }

    internal string? GetMenuItemAriaDisabled(INTMenuItem item) => IsMenuItemDisabled(item) ? "true" : null;

    internal string? GetMenuItemAriaDescribedBy(INTMenuItem item) =>
        NTBadge.GetDescribedBy(TryGetAdditionalAttribute(item, "aria-describedby", out var describedBy) ? describedBy : null, item is INTBadgeable { ShowBadge: true }, GetMenuItemBadgeId(item));

    internal string GetMenuItemAriaLabel(INTMenuItem item) => string.IsNullOrWhiteSpace(item.AriaLabel) ? item.Label : item.AriaLabel;

    internal string GetMenuItemClass(INTMenuItem item) {
        var disabled = IsMenuItemDisabled(item);
        var additionalClass = GetMenuItemAdditionalClass(item);
        return additionalClass is not null
            ? CssClassBuilder.Create("nt-menu-item").AddClass(additionalClass).AddClass("nt-menu-item-selected", item.Selected).AddClass("nt-menu-item-disabled", disabled).Build()
            : (item.Selected, disabled) switch {
                (true, true) => "nt-menu-item nt-menu-item-selected nt-menu-item-disabled",
                (true, false) => "nt-menu-item nt-menu-item-selected",
                (false, true) => "nt-menu-item nt-menu-item-disabled",
                _ => "nt-menu-item"
            };
    }

    internal string GetMenuLabelClass(NTMenuLabelItem item) {
        var additionalClass = GetMenuItemAdditionalClass(item);
        return additionalClass is not null ? CssClassBuilder.Create("nt-menu-label").AddClass(additionalClass).Build() : "nt-menu-label";
    }

    internal string? GetMenuItemDisabledAttribute(INTMenuItem item) => IsMenuItemDisabled(item) ? "true" : null;

    internal string? GetMenuItemPopoverTarget(INTMenuItem item) => CloseOnContentClick && !IsMenuItemDisabled(item) ? ElementId : null;

    internal string? GetMenuItemSelectedAttribute(INTMenuItem item) => item.Selected ? "true" : null;

    internal string? GetMenuItemTabIndex(INTMenuItem item) => IsMenuItemDisabled(item) ? "-1" : null;

    internal async Task HandleMenuButtonItemClickAsync(NTMenuButtonItem item, MouseEventArgs args) {
        if (IsMenuItemDisabled(item) || !item.HasInteractiveCallback) {
            return;
        }

        await item.OnClickCallback.InvokeAsync(args);
    }

    internal static bool IconStateEquals(NTIcon? previousIcon, NTIcon? currentIcon) {
        if (ReferenceEquals(previousIcon, currentIcon)) {
            return true;
        }

        if (previousIcon is null || currentIcon is null) {
            return false;
        }

        return previousIcon.GetType() == currentIcon.GetType()
            && previousIcon.Icon == currentIcon.Icon
            && previousIcon.Appearance == currentIcon.Appearance
            && previousIcon.Color == currentIcon.Color
            && previousIcon.Size == currentIcon.Size
            && previousIcon.ElementId == currentIcon.ElementId
            && previousIcon.ElementLang == currentIcon.ElementLang
            && previousIcon.ElementTitle == currentIcon.ElementTitle
            && AdditionalAttributesEqual(previousIcon.AdditionalAttributes, currentIcon.AdditionalAttributes);
    }

    internal bool IsMenuItemDisabled(INTMenuItem item) => Disabled || item.Disabled;

    /// <summary>
    ///     Tracks a registered menu item so the menu can render constrained Material 3 menu content.
    /// </summary>
    internal void RegisterMenuItem(INTMenuItem item) {
        if (item is not null && !_menuItems.Contains(item)) {
            _menuItems.Add(item);
            StateHasChanged();
        }
    }

    internal void NotifyMenuItemChanged(INTMenuItem item) {
        if (item is not null && _menuItems.Contains(item)) {
            _ = InvokeAsync(StateHasChanged);
        }
    }

    internal RenderFragment RenderMenuItemContent(INTMenuItem item, NTIcon? trailingIcon = null) => builder => {
        builder.AddContent(0, ButtonRipple);

        if (item.Icon is not null) {
            builder.OpenElement(1, "span");
            builder.AddAttribute(2, "class", "nt-menu-item-icon");
            builder.AddAttribute(3, "aria-hidden", "true");
            builder.AddContent(4, item.Icon.Render());
            builder.CloseElement();
        }

        builder.OpenElement(5, "span");
        builder.AddAttribute(6, "class", "nt-menu-item-label");
        builder.AddContent(7, item.Label);
        builder.CloseElement();

        // A badge shares the trailing grid column with any trailing icon.
        var badge = item as INTBadgeable;
        var showBadge = badge is { ShowBadge: true };
        var wrapTrailing = showBadge && trailingIcon is not null;
        if (wrapTrailing) {
            builder.OpenElement(8, "span");
            builder.AddAttribute(9, "class", "nt-menu-item-trailing");
        }

        if (showBadge) {
            builder.OpenComponent<NTBadge>(10);
            builder.AddComponentParameter(11, nameof(NTBadge.ElementId), GetMenuItemBadgeId(item));
            builder.AddComponentParameter(12, nameof(NTBadge.Content), badge!.BadgeContent);
            builder.AddComponentParameter(13, nameof(NTBadge.AriaLabel), badge.BadgeAriaLabel);
            builder.AddComponentParameter(14, nameof(NTBadge.Placement), NTBadgePlacement.Inline);
            builder.CloseComponent();
        }

        if (trailingIcon is not null) {
            builder.OpenElement(15, "span");
            builder.AddAttribute(16, "class", "nt-menu-item-trailing-icon");
            builder.AddAttribute(17, "aria-hidden", "true");
            builder.AddContent(18, trailingIcon.Render());
            builder.CloseElement();
        }

        if (wrapTrailing) {
            builder.CloseElement();
        }
    };

    private string GetMenuItemBadgeId(INTMenuItem item) => $"{ComponentIdentifier}-item-{_menuItems.IndexOf(item)}-badge";

    /// <summary>
    ///     Unregisters a menu item when it is removed.
    /// </summary>
    internal void UnregisterMenuItem(INTMenuItem item) {
        if (item is not null && _menuItems.Remove(item)) {
            StateHasChanged();
        }
    }

    private static IEnumerable<KeyValuePair<string, object>> GetMenuItemAdditionalAttributesCore(IReadOnlyDictionary<string, object?> additionalAttributes) {
        foreach (var attribute in additionalAttributes) {
            if (attribute.Value is not null && !string.Equals(attribute.Key, "class", StringComparison.OrdinalIgnoreCase)) {
                yield return new KeyValuePair<string, object>(attribute.Key, attribute.Value);
            }
        }
    }

    private static bool AdditionalAttributesEqual(IReadOnlyDictionary<string, object>? previousAttributes, IReadOnlyDictionary<string, object>? currentAttributes) {
        if (ReferenceEquals(previousAttributes, currentAttributes)) {
            return true;
        }

        if (previousAttributes is null || currentAttributes is null || previousAttributes.Count != currentAttributes.Count) {
            return false;
        }

        foreach (var attribute in previousAttributes) {
            if (!currentAttributes.TryGetValue(attribute.Key, out var currentValue) || !Equals(attribute.Value, currentValue)) {
                return false;
            }
        }

        return true;
    }

    private static string? GetMenuItemAdditionalClass(INTMenuItem item) =>
            TryGetAdditionalAttribute(item, "class", out var @class) ? @class?.ToString() : null;
}

/// <summary>
///     Visual density options for <see cref="NTMenu" />.
/// </summary>
public enum NTMenuAppearance {

    /// <summary>
    ///     Standard touch-friendly Material menu appearance.
    /// </summary>
    Standard,

    /// <summary>
    ///     Compact desktop-oriented appearance with one smaller typography step and tighter item spacing.
    /// </summary>
    Compact
}
