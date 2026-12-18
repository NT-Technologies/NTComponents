using Microsoft.AspNetCore.Components;
using NTComponents.CodeDocumentation;
using NTComponents.Core;

namespace NTComponents;

/// <summary>
///     A slide rendered by <see cref="NTCarousel" /> with separate media and stable content layers.
/// </summary>
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.SsrCompatible,
    CompatibilitySummary = "Renders a labeled, focusable slide that the parent carousel script enhances.",
    CompatibilityDetails = "The item remains readable in static SSR. Keyline sizing, media parallax, roving focus, and pointer settlement are supplied by the parent carousel's page script, which runs without interactivity.")]
public partial class NTCarouselItem {

    /// <summary>
    ///     Gets or sets the content-specific accessible item name. Position and total are appended automatically.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string AriaLabel { get; set; } = default!;

    /// <summary>
    ///     Gets or sets the item width divided by its height for the multi-aspect-ratio layout.
    /// </summary>
    [Parameter]
    public double? AspectRatio { get; set; }

    /// <summary>
    ///     Gets or sets an optional background image URL for the parallax media layer.
    /// </summary>
    [Parameter]
    public string? BackgroundImageSrc { get; set; }

    /// <summary>
    ///     Gets or sets the stable content rendered above the media layer.
    /// </summary>
    [Parameter, EditorRequired]
    public RenderFragment ChildContent { get; set; } = default!;

    /// <summary>
    ///     Gets or sets whether this item is unavailable for activation.
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <inheritdoc />
    public override string? ElementClass => CssClassBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddClass("nt-carousel-item")
        .AddClass("nt-carousel-item-clickable", IsClickable)
        .AddClass("nt-carousel-item-disabled", Disabled)
        .Build();

    /// <inheritdoc />
    public override string? ElementStyle => CssStyleBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .Build();

    /// <summary>
    ///     Gets or sets whether clickable items display the shared ripple effect.
    /// </summary>
    [Parameter]
    public bool EnableRipple { get; set; } = true;

    /// <summary>
    ///     Gets or sets the URL the item opens. The whole item becomes a native link, so it navigates in static SSR and supports
    ///     opening in a new tab. Do not put other links or buttons in <see cref="ChildContent" /> when this is set.
    /// </summary>
    [Parameter]
    public string? Href { get; set; }

    /// <summary>
    ///     Gets or sets arbitrary media content, such as an image or muted video, rendered in the parallax layer.
    /// </summary>
    [Parameter]
    public RenderFragment? MediaContent { get; set; }

    /// <summary>
    ///     Gets or sets the callback invoked when the item is activated.
    /// </summary>
    [Parameter]
    public EventCallback OnClickCallback { get; set; }

    /// <summary>
    ///     Gets or sets the browsing context the item's link opens in, such as <c>_blank</c>, when <see cref="Href" /> is provided.
    /// </summary>
    [Parameter]
    public string? Target { get; set; }

    [CascadingParameter]
    private NTCarousel _carousel { get; set; } = default!;

    private bool HasLink => !string.IsNullOrWhiteSpace(Href);

    private bool IsClickable => HasLink || OnClickCallback.HasDelegate;

    private string? MediaStyle => string.IsNullOrWhiteSpace(BackgroundImageSrc) ? null : CssStyleBuilder.Create().AddStyle("background-image", $"url('{BackgroundImageSrc}')").Build();

    /// <inheritdoc />
    protected override void OnParametersSet() {
        base.OnParametersSet();
        if (AspectRatio is { } aspectRatio && (!double.IsFinite(aspectRatio) || aspectRatio is < (9d / 16d) or > (16d / 9d))) {
            throw new ArgumentOutOfRangeException(nameof(AspectRatio), AspectRatio, "The Material 3 multi-aspect ratio must be finite and between 9:16 and 16:9.");
        }

        if (string.IsNullOrWhiteSpace(AriaLabel)) {
            throw new InvalidOperationException($"{nameof(AriaLabel)} is required for {nameof(NTCarouselItem)}.");
        }

        if (_carousel is null) {
            throw new InvalidOperationException($"{nameof(NTCarouselItem)} must be a descendant of {nameof(NTCarousel)}.");
        }
    }
}
