using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using NTComponents.Core;

using NTComponents.CodeDocumentation;
namespace NTComponents;

/// <summary>
///     Material 3 split button that pairs a primary action with a related menu action.
/// </summary>
/// <remarks>
///     <para>
///         Split buttons are made from a leading button for the direct action and a trailing menu button for related alternatives. Use them when the primary action is clear, but nearby secondary
///         actions should remain available without taking equal visual weight.
///     </para>
///     <para>
///         Material 3 split buttons support elevated, filled, tonal, and outlined variants. NTComponents also supports text split buttons as an extension. The trailing button morphs to a full
///         pill shape while expanded, matching the Material 3 activation guidance.
///     </para>
///     <para>
///         Override <see cref="BackgroundColor" />, <see cref="TextColor" />, <see cref="MenuBackgroundColor" />, and <see cref="MenuTextColor" /> only when the resulting contrast remains clear.
///         Elevated split buttons must keep non-zero elevation; other variants must remain flat.
///     </para>
/// </remarks>
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.SsrCompatible,
    CompatibilitySummary = "Renders a native split button and popover menu driven by the component's script.",
    CompatibilityDetails = "Static SSR emits the leading button, the trailing popover trigger, and the menu panel, which opens and closes natively. The component's script syncs expanded state, focus, and outside-click behavior.")]
public partial class NTSplitButton {

    /// <summary>
    ///     Gets or sets the accessible label for the leading action when the visible label is omitted or needs more context.
    /// </summary>
    [Parameter]
    public string? ActionAriaLabel { get; set; }

    /// <summary>
    ///     Gets or sets an optional override for the split button container color.
    /// </summary>
    [Parameter]
    public NTColor? BackgroundColor { get; set; }

    /// <summary>
    ///     Gets or sets the size of both split button segments.
    /// </summary>
    [Parameter]
    public NTSize ButtonSize { get; set; } = NTSize.Small;

    /// <summary>
    ///     Gets or sets the menu content rendered when the trailing segment is expanded.
    /// </summary>
    /// <remarks>
    ///     Prefer children with <c>role="menuitem"</c> or native menu-item semantics. The component supplies the menu container, expansion state, and outside-click close behavior.
    /// </remarks>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    ///     Gets or sets whether clicking inside the menu panel closes it.
    /// </summary>
    [Parameter]
    public bool CloseOnMenuContentClick { get; set; } = true;

    /// <summary>
    ///     Gets or sets whether the split button is disabled.
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <inheritdoc />
    public override string? ElementClass => CssClassBuilder.Create("nt-split-button")
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddClass("nt-split-button-expanded", Expanded)
        .AddClass(Variant switch {
            NTButtonVariant.Elevated => "nt-split-button-elevated",
            NTButtonVariant.Filled => "nt-split-button-filled",
            NTButtonVariant.Tonal => "nt-split-button-tonal",
            NTButtonVariant.Outlined => "nt-split-button-outlined",
            NTButtonVariant.Text => "nt-split-button-text",
            _ => null
        })
        .AddClass(Shape switch {
            ButtonShape.Round => "nt-split-button-shape-round",
            ButtonShape.Square => "nt-split-button-shape-square",
            _ => null
        })
        .AddSize(ButtonSize)
        .AddDisabled(Disabled)
        .Build();

    /// <summary>
    ///     Gets or sets the optional name attribute for the leading action button.
    /// </summary>
    [Parameter]
    public string? ElementName { get; set; }

    /// <inheritdoc />
    public override string? ElementStyle => CssStyleBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddVariable("nt-split-button-bg", BackgroundColor.ToCssNTColorVariable(), BackgroundColor.HasValue)
        .AddVariable("nt-split-button-fg", TextColor.ToCssNTColorVariable(), TextColor.HasValue)
        .Build();

    /// <inheritdoc />
    public override string? JsModulePath => "./_content/NTComponents/Buttons/NTSplitButton.razor.js";

    /// <summary>
    ///     Gets or sets an optional override for the split button elevation.
    /// </summary>
    [Parameter]
    public NTElevation? Elevation { get; set; }

    /// <summary>
    ///     Gets or sets whether the trailing menu button is expanded.
    /// </summary>
    [Parameter]
    public bool Expanded { get; set; }

    /// <summary>
    ///     Gets or sets the callback invoked when <see cref="Expanded" /> changes.
    /// </summary>
    [Parameter]
    public EventCallback<bool> ExpandedChanged { get; set; }

    /// <summary>
    ///     Gets or sets whether ripple effects should render on both segments.
    /// </summary>
    [Parameter]
    public bool EnableRipple { get; set; } = true;

    /// <summary>
    ///     Gets or sets the visible text label for the leading action.
    /// </summary>
    [Parameter]
    public string Label { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets an optional icon rendered before the leading action label.
    /// </summary>
    [Parameter]
    public NTIcon? LeadingIcon { get; set; }

    /// <summary>
    ///     Gets or sets an optional override for the menu panel container color.
    /// </summary>
    [Parameter]
    public NTColor? MenuBackgroundColor { get; set; }

    /// <summary>
    ///     Gets or sets whether the trailing menu segment is disabled.
    /// </summary>
    [Parameter]
    public bool MenuButtonDisabled { get; set; }

    /// <summary>
    ///     Gets or sets the accessible label for the trailing menu button.
    /// </summary>
    [Parameter]
    public string? MenuButtonLabel { get; set; }

    /// <summary>
    ///     Gets or sets an optional override for the selected menu item container color.
    /// </summary>
    [Parameter]
    public NTColor? MenuSelectedBackgroundColor { get; set; }

    /// <summary>
    ///     Gets or sets an optional override for selected menu item text and icon color.
    /// </summary>
    [Parameter]
    public NTColor? MenuSelectedTextColor { get; set; }

    /// <summary>
    ///     Gets or sets an optional override for the menu panel content color.
    /// </summary>
    [Parameter]
    public NTColor? MenuTextColor { get; set; }

    /// <summary>
    ///     Gets or sets the callback invoked by the leading action segment.
    /// </summary>
    [Parameter]
    public EventCallback<MouseEventArgs> OnClickCallback { get; set; }

    /// <summary>
    ///     Gets or sets the resting shape family for the split button segments.
    /// </summary>
    [Parameter]
    public ButtonShape Shape { get; set; } = ButtonShape.Round;

    /// <summary>
    ///     Gets or sets whether click events should stop propagating.
    /// </summary>
    [Parameter]
    public bool StopPropagation { get; set; }

    /// <summary>
    ///     Gets or sets an optional override for the split button content color.
    /// </summary>
    [Parameter]
    public NTColor? TextColor { get; set; }

    /// <summary>
    ///     Gets or sets the native button type for the leading action.
    /// </summary>
    [Parameter]
    public ButtonType Type { get; set; }

    /// <summary>
    ///     Gets or sets the split button visual variant.
    /// </summary>
    [Parameter]
    public NTButtonVariant Variant { get; set; } = NTButtonVariant.Filled;

    private string? ActionButtonAriaLabel => string.IsNullOrWhiteSpace(ActionAriaLabel) ? null : ActionAriaLabel;
    private string ActionButtonClass => WithElevation("nt-split-button-segment nt-split-button-leading");
    private string ExpandedAttribute => ToLowerInvariantString(Expanded);
    private string EffectiveActionLabel => !string.IsNullOrWhiteSpace(Label) ? Label : ActionAriaLabel ?? "action";
    private string EffectiveMenuAriaLabel => string.IsNullOrWhiteSpace(MenuButtonLabel) ? $"More options for {EffectiveActionLabel}" : MenuButtonLabel;
    private bool HasMenuItems => _menu?.HasActionableMenuItems == true;
    private bool HasVisibleLabel => !string.IsNullOrWhiteSpace(Label);
    private bool IsMenuButtonDisabled => Disabled || MenuButtonDisabled;
    private string MenuAnchorSelector => $"#{MenuButtonId}";
    private string MenuAnchorName => $"--{StableElementId}-anchor";
    private string MenuButtonClass => WithElevation("nt-split-button-segment nt-split-button-trailing");
    private string MenuButtonId => $"{ComponentIdentifier}-menu-button";
    private string MenuButtonStyle => $"anchor-name: {MenuAnchorName};";
    private string MenuId => $"{StableElementId}-menu";
    private string? MenuPopoverTarget => IsMenuButtonDisabled ? null : MenuId;
    private string StableElementId => string.IsNullOrWhiteSpace(ElementId) ? ComponentIdentifier : ElementId;
    private NTIcon MenuIcon => _menuIcon ??= MaterialIcon.ArrowDropDown;

    private string WithElevation(string classes) => Elevation.HasValue ? $"{classes} {Elevation.Value.ToCssClass()}" : classes;

    private static readonly RenderFragment ButtonRipple = NTRipple.RenderHost();
    private bool _backgroundColorWasProvided;
    private bool _elevationWasProvided;
    private NTMenu? _menu;
    private NTIcon? _menuIcon;
    private bool _menuBackgroundColorWasProvided;
    private bool _menuSelectedBackgroundColorWasProvided;
    private bool _menuSelectedTextColorWasProvided;
    private bool _menuTextColorWasProvided;
    private bool _textColorWasProvided;

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters) {
        _backgroundColorWasProvided = false;
        _elevationWasProvided = false;
        _menuBackgroundColorWasProvided = false;
        _menuSelectedBackgroundColorWasProvided = false;
        _menuSelectedTextColorWasProvided = false;
        _menuTextColorWasProvided = false;
        _textColorWasProvided = false;

        foreach (var parameter in parameters) {
            switch (parameter.Name) {
                case nameof(BackgroundColor):
                    _backgroundColorWasProvided = true;
                    break;

                case nameof(Elevation):
                    _elevationWasProvided = true;
                    break;

                case nameof(MenuBackgroundColor):
                    _menuBackgroundColorWasProvided = true;
                    break;

                case nameof(MenuSelectedBackgroundColor):
                    _menuSelectedBackgroundColorWasProvided = true;
                    break;

                case nameof(MenuSelectedTextColor):
                    _menuSelectedTextColorWasProvided = true;
                    break;

                case nameof(MenuTextColor):
                    _menuTextColorWasProvided = true;
                    break;

                case nameof(TextColor):
                    _textColorWasProvided = true;
                    break;
            }
        }

        return base.SetParametersAsync(parameters);
    }

    /// <inheritdoc />
    protected override void OnParametersSet() {
        base.OnParametersSet();

        if (string.IsNullOrWhiteSpace(Label) && LeadingIcon is null) {
            throw new ArgumentException("NTSplitButton requires a non-empty Label unless a LeadingIcon is supplied.", nameof(Label));
        }

        if (string.IsNullOrWhiteSpace(Label) && string.IsNullOrWhiteSpace(ActionAriaLabel)) {
            throw new ArgumentException("Icon-only NTSplitButton actions require a non-empty ActionAriaLabel.", nameof(ActionAriaLabel));
        }

        if (!_backgroundColorWasProvided || !BackgroundColor.HasValue) {
            BackgroundColor = GetDefaultBackgroundColor();
        }

        if (!_elevationWasProvided || !Elevation.HasValue) {
            Elevation = GetDefaultElevation();
        }

        if (!_textColorWasProvided || !TextColor.HasValue) {
            TextColor = GetDefaultTextColor();
        }

        if (!_menuBackgroundColorWasProvided || !MenuBackgroundColor.HasValue) {
            MenuBackgroundColor = NTColor.SurfaceContainerLow;
        }

        if (!_menuSelectedBackgroundColorWasProvided || !MenuSelectedBackgroundColor.HasValue) {
            MenuSelectedBackgroundColor = NTColor.TertiaryContainer;
        }

        if (!_menuSelectedTextColorWasProvided || !MenuSelectedTextColor.HasValue) {
            MenuSelectedTextColor = NTColor.OnTertiaryContainer;
        }

        if (!_menuTextColorWasProvided || !MenuTextColor.HasValue) {
            MenuTextColor = NTColor.OnSurface;
        }

        ValidateVariantColorCombination();
        ValidateVariantElevationCombination();
        ValidateMenuColors();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender) {
        if (firstRender && !HasMenuItems) {
            throw new InvalidOperationException($"NTSplitButton requires at least one {nameof(NTMenuButtonItem)}, {nameof(NTMenuAnchorItem)}, or {nameof(NTMenuSubMenuItem)} child. Use {nameof(NTButton)} for a single action.");
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    /// <summary>
    ///     Receives native popover state changes from the browser.
    /// </summary>
    [JSInvokable]
    public Task NotifySplitButtonExpandedChanged(bool expanded) => SetExpandedAsync(expanded);

    private NTColor GetDefaultBackgroundColor() {
        return Variant switch {
            NTButtonVariant.Elevated => NTColor.SurfaceContainerLow,
            NTButtonVariant.Filled => NTColor.Primary,
            NTButtonVariant.Tonal => NTColor.SecondaryContainer,
            NTButtonVariant.Outlined => NTColor.Transparent,
            NTButtonVariant.Text => NTColor.Transparent,
            _ => throw new ArgumentOutOfRangeException(nameof(Variant), Variant, null)
        };
    }

    private NTElevation GetDefaultElevation() {
        return Variant == NTButtonVariant.Elevated ? NTElevation.Lowest : NTElevation.None;
    }

    private NTColor GetDefaultTextColor() {
        return Variant switch {
            NTButtonVariant.Elevated => NTColor.Primary,
            NTButtonVariant.Filled => NTColor.OnPrimary,
            NTButtonVariant.Tonal => NTColor.OnSecondaryContainer,
            NTButtonVariant.Outlined => NTColor.Primary,
            NTButtonVariant.Text => NTColor.Primary,
            _ => throw new ArgumentOutOfRangeException(nameof(Variant), Variant, null)
        };
    }

    private async Task HandleActionClickAsync(MouseEventArgs args) {
        if (Disabled) {
            return;
        }

        await OnClickCallback.InvokeAsync(args);
    }

    private async Task SetExpandedAsync(bool expanded) {
        if (Expanded == expanded) {
            return;
        }

        Expanded = expanded;
        await ExpandedChanged.InvokeAsync(expanded);
    }

    private static string ToLowerInvariantString(bool value) => value ? "true" : "false";

    private void ValidateBackgroundColorForVariant() {
        if (!BackgroundColor.HasValue) {
            return;
        }

        if (Variant is NTButtonVariant.Outlined or NTButtonVariant.Text) {
            if (BackgroundColor != NTColor.Transparent) {
                throw new InvalidOperationException($"{Variant} split buttons must use a transparent {nameof(BackgroundColor)}.");
            }

            return;
        }

        if (BackgroundColor is NTColor.Transparent) {
            throw new InvalidOperationException($"{Variant} split buttons must use a visible container {nameof(BackgroundColor)}.");
        }
    }

    private void ValidateMenuColors() {
        if (MenuBackgroundColor is NTColor.Transparent) {
            throw new InvalidOperationException($"{nameof(MenuBackgroundColor)} must be a visible menu container color.");
        }

        if (MenuTextColor is NTColor.Transparent) {
            throw new InvalidOperationException($"{nameof(MenuTextColor)} must be a visible menu content color.");
        }

        if (MenuSelectedBackgroundColor is NTColor.Transparent) {
            throw new InvalidOperationException($"{nameof(MenuSelectedBackgroundColor)} must be a visible selected menu item container color.");
        }

        if (MenuSelectedTextColor is NTColor.Transparent) {
            throw new InvalidOperationException($"{nameof(MenuSelectedTextColor)} must be a visible selected menu item content color.");
        }
    }

    private void ValidateVariantColorCombination() {
        ValidateBackgroundColorForVariant();

        if (TextColor is NTColor.Transparent) {
            throw new InvalidOperationException($"{nameof(TextColor)} must be a visible split button content color.");
        }
    }

    private void ValidateVariantElevationCombination() {
        if (!Elevation.HasValue) {
            return;
        }

        if (Variant == NTButtonVariant.Elevated) {
            if (Elevation == NTElevation.None) {
                throw new InvalidOperationException($"{nameof(NTButtonVariant.Elevated)} split buttons must use a non-zero {nameof(Elevation)}.");
            }

            return;
        }

        if (Elevation != NTElevation.None) {
            throw new InvalidOperationException($"{Variant} split buttons must use {nameof(NTElevation.None)} {nameof(Elevation)}.");
        }
    }
}
