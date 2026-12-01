using System.Diagnostics;
using Microsoft.AspNetCore.Components;
using NTComponents.Core;
using NTComponents.Interfaces;

using NTComponents.CodeDocumentation;
namespace NTComponents;

/// <summary>
///     Material 3 floating action button component with icon-only and extended label modes.
/// </summary>
/// <remarks>
///     Use <see cref="NTFabButton" /> for the single most important constructive action on a screen. The icon is always required. When <see cref="Label" /> is supplied the button renders as an
///     extended FAB; otherwise it renders as an icon-only FAB and requires <see cref="AriaLabel" />.
/// </remarks>
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.SsrCompatible,
    CompatibilitySummary = "Renders a native button in static SSR.",
    CompatibilityDetails = "Static SSR renders a native button, including submit and reset types, and the ripple effect runs from the component's script. It has no state of its own that needs interactivity.")]
public partial class NTFabButton : NTButtonBase, INTBadgeable {
    /// <inheritdoc />
    [Parameter]
    public string? BadgeAriaLabel { get; set; }

    /// <inheritdoc />
    [Parameter]
    public string? BadgeContent { get; set; }

    /// <inheritdoc />
    /// <remarks>The badge straddles the container's top-end corner, centered on its rounded edge for every shape.</remarks>
    [Parameter]
    public bool ShowBadge { get; set; }


    /// <summary>
    ///     Gets or sets the accessible name announced for icon-only FABs or a more descriptive name for extended FABs.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    ///     Gets or sets the size of the FAB.
    /// </summary>
    /// <remarks>Supports <see cref="NTSize.Small" />, <see cref="NTSize.Medium" />, and <see cref="NTSize.Large" />. Unsupported enum values map to the nearest supported Material FAB size.</remarks>
    [Parameter]
    public override NTSize ButtonSize { get; set; } = NTSize.Small;

    /// <inheritdoc />
    public override string? ElementClass => CssClassBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddClass("nt-fab-button")
        .AddClass("nt-fab-button-extended", HasLabel)
        .AddClass("nt-fab-button-icon-only", !HasLabel)
        .AddClass(GetPlacementClass())
        .AddClass("nt-button-progress-active", ShowProgress)
        .AddElevation(Elevation)
        .AddSize(EffectiveButtonSize)
        .AddDisabled(Disabled)
        .Build();

    /// <inheritdoc />
    public override string? ElementStyle => CssStyleBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddVariable("nt-fab-bg", BackgroundColor.ToCssNTColorVariable(), BackgroundColor.HasValue)
        .AddVariable("nt-fab-fg", TextColor.ToCssNTColorVariable(), TextColor.HasValue)
        .Build();

    /// <summary>
    ///     Gets or sets the resting elevation of the FAB.
    /// </summary>
    [Parameter]
    public NTElevation Elevation { get; set; } = NTElevation.Medium;

    /// <summary>
    ///     Gets or sets the action icon rendered inside the FAB.
    /// </summary>
    [Parameter, EditorRequired]
    public NTIcon Icon { get; set; } = default!;

    /// <summary>
    ///     Gets or sets the optional visible label. When supplied, the FAB renders as an extended FAB.
    /// </summary>
    [Parameter]
    public string? Label { get; set; }

    /// <summary>
    ///     Gets or sets where the FAB is positioned.
    /// </summary>
    /// <remarks>The default <see cref="NTFabButtonPlacement.Inline" /> keeps the FAB in normal document flow. The corner placements use fixed viewport positioning.</remarks>
    [Parameter]
    public NTFabButtonPlacement Placement { get; set; } = NTFabButtonPlacement.Inline;

    internal string? AriaDescribedBy => DescribedBy(ShowBadge && EffectiveAriaLabel is not null);

    internal string? EffectiveAriaLabel => string.IsNullOrWhiteSpace(AriaLabel) ? null : AriaLabel;

    internal NTSize EffectiveButtonSize => ButtonSize switch {
        NTSize.Smallest => NTSize.Small,
        NTSize.Small => NTSize.Small,
        NTSize.Medium => NTSize.Medium,
        NTSize.Large => NTSize.Large,
        NTSize.Largest => NTSize.Large,
        _ => NTSize.Medium
    };

    internal bool HasLabel => !string.IsNullOrWhiteSpace(Label);

    /// <inheritdoc />
    protected override NTColor EffectiveProgressColor => TextColor ?? NTColor.OnPrimaryContainer;

    /// <inheritdoc />
    protected override NTSize EffectiveProgressSize => EffectiveButtonSize;

    /// <inheritdoc />
    protected override void OnParametersSet() {
        base.OnParametersSet();

        if (Icon is null) {
            throw new ArgumentNullException(nameof(Icon), "NTFabButton requires a non-null Icon parameter.");
        }

        if (!HasLabel && string.IsNullOrWhiteSpace(AriaLabel)) {
            throw new ArgumentException("Icon-only NTFabButton requires a non-empty AriaLabel.", nameof(AriaLabel));
        }

        if (Label?.Contains('\n', StringComparison.Ordinal) == true || Label?.Contains('\r', StringComparison.Ordinal) == true) {
            throw new ArgumentException("NTFabButton Label must not contain line breaks.", nameof(Label));
        }

        if (BackgroundColor is NTColor.Transparent) {
            throw new InvalidOperationException($"{nameof(BackgroundColor)} must be a visible container color.");
        }

        if (TextColor is NTColor.Transparent) {
            throw new InvalidOperationException($"{nameof(TextColor)} must be a visible content color.");
        }

        WarnForUnsupportedSize();
    }

    private string GetPlacementClass() => Placement switch {
        NTFabButtonPlacement.Inline => "nt-fab-button-placement-inline",
        NTFabButtonPlacement.LowerRight => "nt-fab-button-placement-lower-right",
        NTFabButtonPlacement.LowerLeft => "nt-fab-button-placement-lower-left",
        NTFabButtonPlacement.UpperRight => "nt-fab-button-placement-upper-right",
        NTFabButtonPlacement.UpperLeft => "nt-fab-button-placement-upper-left",
        _ => throw new ArgumentOutOfRangeException(nameof(Placement), Placement, null)
    };

    private void WarnForUnsupportedSize() {
        if (ButtonSize is NTSize.Smallest) {
            Debug.WriteLine($"{nameof(NTFabButton)} does not support {nameof(NTSize.Smallest)}. Rendering with {nameof(NTSize.Small)}.");
            return;
        }

        if (ButtonSize is NTSize.Largest) {
            Debug.WriteLine($"{nameof(NTFabButton)} does not support {nameof(NTSize.Largest)}. Rendering with {nameof(NTSize.Large)}.");
        }
    }
}
