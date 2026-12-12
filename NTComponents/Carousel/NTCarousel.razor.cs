using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using NTComponents.CodeDocumentation;
using NTComponents.Core;

namespace NTComponents;

/// <summary>
///     A progressively enhanced Material 3 carousel with responsive keyline layouts, native scrolling, pointer dragging, parallax media, and accessible keyboard navigation.
/// </summary>
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.SsrCompatible,
    CompatibilitySummary = "Renders an accessible native-scrolling carousel and enhances it with Material 3 keyline motion through its page script.",
    CompatibilityDetails = "Static SSR emits ordered slides, labels, and a usable overflow surface. Its page script, which runs without interactivity, adds keyline sizing, parallax, momentum, autoplay, and dragging.")]
public partial class NTCarousel {

    /// <summary>
    ///     Gets or sets whether mouse and pen dragging can scroll the carousel. Touch scrolling remains native.
    /// </summary>
    [Parameter]
    public bool AllowDragging { get; set; } = true;

    /// <summary>
    ///     Gets or sets the accessible content name for the carousel.
    /// </summary>
    [Parameter, EditorRequired]
    public string AriaLabel { get; set; } = default!;

    /// <summary>
    ///     Gets or sets the Material 3 carousel layout.
    /// </summary>
    [Parameter]
    public CarouselAppearance Appearance { get; set; } = CarouselAppearance.MultiBrowse;

    /// <summary>
    ///     Gets or sets the optional autoplay interval in seconds. A null value disables autoplay.
    /// </summary>
    [Parameter]
    public double? AutoPlayInterval { get; set; }

    /// <summary>
    ///     Gets or sets the optional carousel background color.
    /// </summary>
    [Parameter]
    public NTColor? BackgroundColor { get; set; }

    /// <summary>
    ///     Gets or sets the carousel items.
    /// </summary>
    [Parameter, EditorRequired]
    public RenderFragment ChildContent { get; set; } = default!;

    /// <summary>
    ///     Gets or sets whether a row of dots below the carousel shows each item, highlights the current one, and moves to an item when
    ///     its dot is clicked.
    /// </summary>
    /// <remarks>
    ///     With <see cref="AutoPlayInterval" /> set, the current dot fills like a progress bar until the next item. Rotation pauses only
    ///     while the current dot or the carousel is held, not on hover; letting go on the same item continues the progress where it
    ///     stopped. The page script adds the dots, including in static server rendering, and the row keeps its height until it does.
    ///     The dots stay out of the tab order: the items themselves take arrow keys, and the pause button stops rotation.
    /// </remarks>
    [Parameter]
    public bool ShowIndicators { get; set; }

    /// <summary>
    ///     Gets or sets whether scrolling settles on item keylines.
    /// </summary>
    [Parameter]
    public bool EnableSnapping { get; set; } = true;

    /// <inheritdoc />
    public override string? ElementClass => CssClassBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddClass("nt-carousel")
        .AddClass("nt-carousel-snapping", EnableSnapping)
        .Build();

    /// <inheritdoc />
    public override string? ElementStyle => CssStyleBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddVariable("nt-carousel-background-color", BackgroundColor.GetValueOrDefault(), BackgroundColor.HasValue)
        .AddVariable("nt-carousel-indicator-progress-color", IndicatorProgressColor.GetValueOrDefault(), IndicatorProgressColor.HasValue)
        .AddVariable("nt-carousel-indicator-track-color", IndicatorTrackColor.GetValueOrDefault(), IndicatorTrackColor.HasValue)
        .AddVariable("nt-carousel-height", $"{ItemHeight}px")
        .Build();

    /// <summary>
    ///     Gets or sets the color of the current dot and of its progress fill when <see cref="ShowIndicators" /> is on. Defaults to the
    ///     primary color.
    /// </summary>
    [Parameter]
    public NTColor? IndicatorProgressColor { get; set; }

    /// <summary>
    ///     Gets or sets the color of the track the current dot's progress fills during autoplay. Defaults to on-surface-variant at 30%
    ///     opacity. Pick a color that contrasts with <see cref="IndicatorProgressColor" />.
    /// </summary>
    [Parameter]
    public NTColor? IndicatorTrackColor { get; set; }

    /// <summary>
    ///     Gets or sets whether the carousel uses a named region landmark instead of a group.
    /// </summary>
    [Parameter]
    public bool IsLandmark { get; set; }

    /// <summary>
    ///     Gets or sets the horizontal item height in CSS pixels.
    /// </summary>
    [Parameter]
    public int ItemHeight { get; set; } = 240;

    /// <inheritdoc />
    public override string? JsModulePath => "./_content/NTComponents/Carousel/NTCarousel.razor.js";

    /// <summary>
    ///     Gets or sets whether hovering the carousel with a mouse or pen pauses <see cref="AutoPlayInterval" /> rotation until the
    ///     pointer leaves. When not set, hovering pauses rotation unless <see cref="ShowIndicators" /> is on, where the current dot's
    ///     progress keeps running.
    /// </summary>
    /// <remarks>
    ///     With dots shown, a hover pause freezes the current dot's progress and continues it when the pointer leaves; without them,
    ///     a fresh interval starts. Touch has no hover: holding the carousel pauses it instead. Works in static server rendering.
    /// </remarks>
    [Parameter]
    public bool? PauseOnHover { get; set; }

    /// <summary>
    ///     Gets or sets whether the carousel loops endlessly: the first item follows the last, in both directions, when dragging,
    ///     swiping, using arrow keys or dots, and during autoplay.
    /// </summary>
    /// <remarks>
    ///     The page script runs the loop, including in static server rendering; before it runs, the items scroll as a normal row. A
    ///     loop needs at least two items. When there are too few to fill every visible slot plus the ones entering and leaving, the
    ///     script adds copies of the items that are inert and hidden from assistive technology, so only the real items take focus,
    ///     handle clicks, and get dots.
    /// </remarks>
    [Parameter]
    public bool Loop { get; set; }

    /// <summary>
    ///     Gets or sets the optional maximum width of a large item in CSS pixels.
    /// </summary>
    [Parameter]
    public int? MaxLargeItemWidth { get; set; }

    /// <summary>
    ///     Gets or sets the callback raised when scrolling settles on a different logical item.
    /// </summary>
    [Parameter]
    public EventCallback<int> OnIndexChanged { get; set; }

    /// <summary>
    ///     Gets or sets the target width of large multi-browse items in CSS pixels. The layout may adjust it to fit complete keyline arrangements.
    /// </summary>
    [Parameter]
    public int PreferredItemWidth { get; set; } = 186;

    private string LayoutName => Appearance switch {
        CarouselAppearance.MultiBrowse => "multi-browse",
        CarouselAppearance.Uncontained => "uncontained",
        CarouselAppearance.UncontainedMultiAspectRatio => "uncontained-multi-aspect-ratio",
        CarouselAppearance.Hero => "hero",
        CarouselAppearance.CenterAlignedHero => "center-aligned-hero",
        CarouselAppearance.FullScreen => "full-screen",
        _ => throw new ArgumentOutOfRangeException(nameof(Appearance), Appearance, null)
    };
    private string Role => IsLandmark ? "region" : "group";

    /// <summary>
    ///     Receives the settled logical index from the browser controller.
    /// </summary>
    [JSInvokable]
    public Task NotifyIndexChangedAsync(int index) => OnIndexChanged.InvokeAsync(index);

    /// <inheritdoc />
    protected override void OnParametersSet() {
        base.OnParametersSet();

        if (string.IsNullOrWhiteSpace(AriaLabel)) {
            throw new InvalidOperationException($"{nameof(AriaLabel)} is required for {nameof(NTCarousel)}.");
        }

        if (AutoPlayInterval is { } autoPlayInterval && (!double.IsFinite(autoPlayInterval) || autoPlayInterval <= 0)) {
            throw new ArgumentOutOfRangeException(nameof(AutoPlayInterval), AutoPlayInterval, "Autoplay must be a finite value greater than zero seconds.");
        }

        if (MaxLargeItemWidth is <= 0) {
            throw new ArgumentOutOfRangeException(nameof(MaxLargeItemWidth), MaxLargeItemWidth, "The maximum large item width must be greater than zero.");
        }

        if (PreferredItemWidth <= 0) {
            throw new ArgumentOutOfRangeException(nameof(PreferredItemWidth), PreferredItemWidth, "The preferred item width must be greater than zero.");
        }

        if (ItemHeight <= 0) {
            throw new ArgumentOutOfRangeException(nameof(ItemHeight), ItemHeight, "The item height must be greater than zero.");
        }

        if (!Enum.IsDefined(Appearance)) {
            throw new ArgumentOutOfRangeException(nameof(Appearance), Appearance, "The carousel appearance must be a defined value.");
        }

        if (Appearance == CarouselAppearance.FullScreen && !EnableSnapping) {
            throw new InvalidOperationException("The full-screen Material 3 layout requires snapping.");
        }
    }
}

/// <summary>
///     Material 3 carousel appearance variants for <see cref="NTCarousel" />.
/// </summary>
public enum CarouselAppearance {

    /// <summary>
    ///     Horizontal contained layout showing large, medium, and small items.
    /// </summary>
    MultiBrowse = 0,

    /// <summary>
    ///     Horizontal uncontained row with uniform item sizing.
    /// </summary>
    Uncontained = 1,

    /// <summary>
    ///     Horizontal uncontained row where item widths vary by aspect ratio.
    /// </summary>
    UncontainedMultiAspectRatio = 2,

    /// <summary>
    ///     Horizontal contained layout with one dominant item and a trailing preview.
    /// </summary>
    Hero = 3,

    /// <summary>
    ///     Horizontal contained hero layout centered between previews.
    /// </summary>
    CenterAlignedHero = 4,

    /// <summary>
    ///     Vertical edge-to-edge layout showing one item per viewport.
    /// </summary>
    FullScreen = 5
}
