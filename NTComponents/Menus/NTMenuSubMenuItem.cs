using System.ComponentModel;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

using NTComponents.CodeDocumentation;
using NTComponents.Interfaces;
namespace NTComponents;

/// <summary>
///     Represents a menu item that opens a nested submenu.
/// </summary>
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.SsrCompatible,
    CompatibilitySummary = "Renders a submenu trigger and surface inside NTMenu.",
    CompatibilityDetails = "Static SSR emits the submenu surface and trigger. Hover, keyboard, focus, and closing behavior come from the parent menu's script.")]
public class NTMenuSubMenuItem : Microsoft.AspNetCore.Components.IComponent, INTMenuItem, INTBadgeable, IDisposable {
    private readonly string _componentId = $"nt-menu-submenu-{Guid.NewGuid():N}";
    private NTMenu? _registeredParent;

    /// <inheritdoc />
    [Parameter(CaptureUnmatchedValues = true)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Dictionary<string, object?>? AdditionalAttributes { get; set; }

    IReadOnlyDictionary<string, object?>? INTMenuItem.AdditionalAttributes => AdditionalAttributes;

    /// <inheritdoc />
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <inheritdoc />
    [Parameter]
    public string? BadgeAriaLabel { get; set; }

    /// <inheritdoc />
    [Parameter]
    public string? BadgeContent { get; set; }

    /// <inheritdoc />
    /// <remarks>Menu items show the badge inline in the trailing position.</remarks>
    [Parameter]
    public bool ShowBadge { get; set; }

    /// <summary>
    ///     Gets or sets the nested menu content.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    [Parameter]
    public bool Disabled { get; set; }

    /// <inheritdoc />
    [Parameter]
    public NTIcon? Icon { get; set; }

    /// <inheritdoc />
    public bool IsActionable => true;

    /// <inheritdoc />
    [Parameter]
    [EditorRequired]
    public string Label { get; set; } = string.Empty;

    /// <summary>
    ///     The parent menu that owns this item.
    /// </summary>
    [CascadingParameter]
    public NTMenu? Parent { get; set; }

    /// <inheritdoc />
    [Parameter]
    public bool Selected { get; set; }

    // Derived from the fixed component id once instead of on every render.
    private string AnchorName => _anchorName ??= $"--{_componentId}-anchor";
    private string AnchorSelector => _anchorSelector ??= $"#{ButtonId}";
    private string ButtonId => _buttonId ??= $"{_componentId}-button";
    private string ButtonStyle => _buttonStyle ??= $"anchor-name: {AnchorName};";
    private string SubMenuId => _subMenuId ??= $"{_componentId}-menu";
    private string? _anchorName;
    private string? _anchorSelector;
    private string? _buttonId;
    private string? _buttonStyle;
    private string? _subMenuId;
    private static NTIcon TrailingIcon => MaterialIcon.ChevronRight;

    /// <inheritdoc />
    public void Attach(RenderHandle renderHandle) { }

    /// <inheritdoc />
    public void Dispose() {
        _registeredParent?.UnregisterMenuItem(this);
        _registeredParent = null;
    }

    /// <inheritdoc />
    public RenderFragment Render(NTMenu owner) => builder => {
        var sequence = 0;
        builder.OpenElement(sequence++, "button");
        builder.SetKey(this);
        builder.AddMultipleAttributes(sequence++, NTMenu.GetMenuItemAdditionalAttributes(this));
        builder.AddAttribute(sequence++, "class", owner.GetMenuItemClass(this));
        builder.AddAttribute(sequence++, "id", ButtonId);
        builder.AddAttribute(sequence++, "style", ButtonStyle);
        builder.AddAttribute(sequence++, "type", "button");
        builder.AddAttribute(sequence++, "role", "menuitem");
        builder.AddAttribute(sequence++, "aria-disabled", owner.GetMenuItemAriaDisabled(this));
        builder.AddAttribute(sequence++, "aria-haspopup", "menu");
        builder.AddAttribute(sequence++, "aria-controls", SubMenuId);
        builder.AddAttribute(sequence++, "aria-expanded", "false");
        builder.AddAttribute(sequence++, "aria-label", owner.GetMenuItemAriaLabel(this));
        builder.AddAttribute(sequence++, "aria-describedby", owner.GetMenuItemAriaDescribedBy(this));
        builder.AddAttribute(sequence++, "aria-selected", owner.GetMenuItemSelectedAttribute(this));
        builder.AddAttribute(sequence++, "data-nt-menu-disabled", owner.GetMenuItemDisabledAttribute(this));
        builder.AddAttribute(sequence++, "data-nt-menu-submenu-trigger", "true");
        builder.AddAttribute(sequence++, "popovertarget", owner.IsMenuItemDisabled(this) ? null : SubMenuId);
        builder.AddAttribute(sequence++, "popovertargetaction", "toggle");
        builder.AddContent(sequence++, owner.RenderMenuItemContent(this, TrailingIcon));
        builder.CloseElement();

        builder.OpenComponent<NTMenu>(sequence++);
        builder.SetKey(SubMenuId);
        builder.AddAttribute(sequence++, nameof(NTMenu.ElementId), SubMenuId);
        builder.AddAttribute(sequence++, "class", "nt-menu-submenu");
        builder.AddAttribute(sequence++, nameof(NTMenu.AnchorName), AnchorName);
        builder.AddAttribute(sequence++, nameof(NTMenu.AnchorSelector), AnchorSelector);
        builder.AddAttribute(sequence++, nameof(NTMenu.Appearance), owner.Appearance);
        builder.AddAttribute(sequence++, nameof(NTMenu.AriaLabel), owner.GetMenuItemAriaLabel(this));
        builder.AddAttribute(sequence++, nameof(NTMenu.CloseOnContentClick), owner.CloseOnContentClick);
        builder.AddAttribute(sequence++, nameof(NTMenu.ContainerColor), owner.ContainerColor);
        builder.AddAttribute(sequence++, nameof(NTMenu.Disabled), owner.IsMenuItemDisabled(this));
        builder.AddAttribute(sequence++, nameof(NTMenu.Elevation), owner.Elevation);
        builder.AddAttribute(sequence++, nameof(NTMenu.IsSubMenu), true);
        builder.AddAttribute(sequence++, nameof(NTMenu.SelectedContainerColor), owner.SelectedContainerColor);
        builder.AddAttribute(sequence++, nameof(NTMenu.SelectedTextColor), owner.SelectedTextColor);
        builder.AddAttribute(sequence++, nameof(NTMenu.TextColor), owner.TextColor);
        builder.AddAttribute(sequence++, nameof(NTMenu.ChildContent), ChildContent);
        builder.CloseComponent();
    };

    /// <inheritdoc />
    public Task SetParametersAsync(ParameterView parameters) {
        var previousParent = Parent;
        var previousAriaLabel = AriaLabel;
        var previousDisabled = Disabled;
        var previousIcon = Icon;
        var previousLabel = Label;
        var previousSelected = Selected;
        var previousBadge = (ShowBadge, BadgeContent, BadgeAriaLabel);
        parameters.SetParameterProperties(this);

        if (Parent is null) {
            throw new InvalidOperationException($"{GetType().Name} must be used inside an {nameof(NTMenu)}.");
        }

        if (string.IsNullOrWhiteSpace(Label)) {
            throw new InvalidOperationException($"{GetType().Name} requires a non-empty {nameof(Label)}.");
        }

        if (!ReferenceEquals(previousParent, Parent)) {
            _registeredParent?.UnregisterMenuItem(this);
            Parent.RegisterMenuItem(this);
            _registeredParent = Parent;
        }
        else if (_registeredParent is not null && (previousBadge != (ShowBadge, BadgeContent, BadgeAriaLabel) || RenderedStateChanged(previousAriaLabel, previousDisabled, previousIcon, previousLabel, previousSelected))) {
            Parent.NotifyMenuItemChanged(this);
        }

        return Task.CompletedTask;
    }

    private bool RenderedStateChanged(string? previousAriaLabel, bool previousDisabled, NTIcon? previousIcon, string previousLabel, bool previousSelected) =>
        previousAriaLabel != AriaLabel || previousDisabled != Disabled || !NTMenu.IconStateEquals(previousIcon, Icon) || previousLabel != Label || previousSelected != Selected;
}
