using Microsoft.AspNetCore.Components;
using NTComponents.CodeDocumentation;
using NTComponents.Core;

namespace NTComponents;

/// <summary>Lays out a Material 3 card's thumbnail, headline, subhead, media, supporting text, and action slots inside <see cref="NTGridView{TItem}" /> item content.</summary>
/// <remarks>
/// <para>
/// This is the standard card layout from the Material 3 design kit. Without a thumbnail, media runs edge to edge across the top,
/// followed by the headline, subhead, supporting text, and actions. With a thumbnail, the card opens with a header that sets the
/// thumbnail beside the headline and subhead, the way a card names its author or source, and the media follows the header.
/// </para>
/// <para>
/// <see cref="Headline" /> is required. The other slots are optional. The media slot holds one element: set <see cref="Image" /> or
/// <see cref="Media" />, not both. The thumbnail holds one element: set at most one of <see cref="LeadingIcon" />,
/// <see cref="LeadingAvatar" />, <see cref="LeadingImage" />, and <see cref="Leading" />. Material 3 puts a card's buttons at its
/// end: an outlined button for a secondary action before a filled button for the primary one.
/// </para>
/// <para>
/// <see cref="Trailing" /> holds an icon button or overflow menu at the end of the header, or beside the headline when the card has
/// no thumbnail. Clicks in the trailing slot and in <see cref="Actions" /> stay with their controls and don't activate the card.
/// </para>
/// <para>
/// In a selectable grid the card's top corner shows a radio button or checkbox for its selection, so the trailing slot takes no
/// content. Set <see cref="NTItemsViewBase{TItem, TDerived}.ShowSelectionControl" /> to false to use the trailing slot and show
/// selection another way.
/// </para>
/// </remarks>
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.SsrCompatible,
    CompatibilitySummary = "Renders static card slots.",
    CompatibilityDetails = "All slots render in static SSR; interactivity comes only from the content placed in them.")]
public partial class NTGridItemContent {
    private const int _maxLines = 3;

    /// <summary>Gets or sets the card's headline, the subject of the card such as an album or article name.</summary>
    [Parameter, EditorRequired]
    public string? Headline { get; set; }

    /// <summary>Gets or sets an icon as the card's thumbnail, in the header beside the headline.</summary>
    [Parameter]
    public NTIcon? LeadingIcon { get; set; }

    /// <summary>Gets or sets one or two characters shown in a 40dp circular avatar as the card's thumbnail, in the header beside the headline.</summary>
    [Parameter]
    public string? LeadingAvatar { get; set; }

    /// <summary>Gets or sets the source of a 40dp circular avatar image as the card's thumbnail, in the header beside the headline. The image is decorative; the headline names the item.</summary>
    [Parameter]
    public string? LeadingImage { get; set; }

    /// <summary>Gets or sets another thumbnail, such as a logo or a custom avatar, in the header beside the headline.</summary>
    [Parameter]
    public RenderFragment? Leading { get; set; }

    /// <summary>Gets or sets an icon button or overflow menu at the end of the header, or beside the headline when the card has no thumbnail.</summary>
    [Parameter]
    public RenderFragment? Trailing { get; set; }

    /// <summary>Gets or sets the subhead below the headline, such as a byline, place, or date.</summary>
    [Parameter]
    public string? Subhead { get; set; }

    /// <summary>Gets or sets the supporting text below the headline and subhead.</summary>
    [Parameter]
    public string? SupportingText { get; set; }

    /// <summary>Gets or sets how many lines of supporting text show before it is truncated, from 1 to 3.</summary>
    [Parameter]
    public int SupportingTextMaxLines { get; set; } = 2;

    /// <summary>Gets or sets the source of a 16:9 image across the card, at the top or below the header. The image is decorative; the headline names the item.</summary>
    [Parameter]
    public string? Image { get; set; }

    /// <summary>Gets or sets other media across the card, at the top or below the header, such as a video, map, or illustration.</summary>
    [Parameter]
    public RenderFragment? Media { get; set; }

    /// <summary>Gets or sets content rendered after the supporting text, such as chips or a rating.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Gets or sets the card's actions, aligned to the end of its last row: in Material 3, an outlined secondary button before a filled primary one.</summary>
    [Parameter]
    public RenderFragment? Actions { get; set; }

    [CascadingParameter]
    private NTViewItemSelection? Selection { get; set; }

    private bool HasLeading => LeadingIcon is not null || !string.IsNullOrWhiteSpace(LeadingAvatar) || !string.IsNullOrWhiteSpace(LeadingImage) || Leading is not null;

    private bool HasMedia => !string.IsNullOrWhiteSpace(Image) || Media is not null;

    // Without a thumbnail the headline is in the text block; with one, the block holds only supporting content.
    private bool HasTextBlock => !HasLeading || !string.IsNullOrWhiteSpace(SupportingText) || ChildContent is not null;

    private string? SelectionIcon => Selection switch {
        null => null,
        { Multiple: true } => Selection.Selected ? "check_box" : "check_box_outline_blank",
        _ => Selection.Selected ? "radio_button_checked" : "radio_button_unchecked"
    };

    private string SupportingClass => $"nt-grid-item-supporting nt-grid-item-supporting-lines-{Math.Clamp(SupportingTextMaxLines, 1, _maxLines)}";

    /// <inheritdoc />
    public override string? ElementClass => CssClassBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddClass("nt-grid-item-content")
        .AddClass("nt-grid-item-content-selectable", Selection is not null)
        .AddClass("nt-grid-item-content-media-end", HasMedia && !HasTextBlock && Actions is null)
        .Build();

    /// <inheritdoc />
    public override string? ElementStyle => CssStyleBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .Build();

    /// <inheritdoc />
    protected override void OnParametersSet() {
        base.OnParametersSet();
        if (!string.IsNullOrWhiteSpace(Image) && Media is not null) {
            throw new InvalidOperationException($"{nameof(NTGridItemContent)} shows one media element. Set {nameof(Image)} or {nameof(Media)}, not both.");
        }

        var leadingCount = (LeadingIcon is not null ? 1 : 0) + (!string.IsNullOrWhiteSpace(LeadingAvatar) ? 1 : 0) + (!string.IsNullOrWhiteSpace(LeadingImage) ? 1 : 0) + (Leading is not null ? 1 : 0);
        if (leadingCount > 1) {
            throw new InvalidOperationException($"{nameof(NTGridItemContent)} shows one leading element. Set only one of {nameof(LeadingIcon)}, {nameof(LeadingAvatar)}, {nameof(LeadingImage)}, or {nameof(Leading)}.");
        }

        if (Selection is not null && Trailing is not null) {
            throw new InvalidOperationException($"In a selectable NTGridView the card's top corner holds the selection control, so {nameof(NTGridItemContent)} takes no {nameof(Trailing)} content. Remove it, or set the grid's ShowSelectionControl to false.");
        }
    }
}
