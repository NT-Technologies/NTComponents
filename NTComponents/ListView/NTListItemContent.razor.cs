using Microsoft.AspNetCore.Components;
using NTComponents.CodeDocumentation;
using NTComponents.Core;

namespace NTComponents;

/// <summary>Lays out a Material 3 list item's leading, content, and trailing slots inside <see cref="NTListView{TItem}" /> item content.</summary>
/// <remarks>
/// <para>
/// <see cref="Headline" /> is required. The leading and trailing slots are optional and hold one element each: set at most one of
/// <see cref="LeadingIcon" />, <see cref="LeadingAvatar" />, <see cref="LeadingImage" />, and <see cref="Leading" />, and at most
/// one of <see cref="TrailingText" />, <see cref="TrailingIcon" />, and <see cref="Trailing" />.
/// </para>
/// <para>
/// In a selectable list the trailing slot holds the radio button or checkbox, so it takes no other content. Set
/// <see cref="NTItemsViewBase{TItem, TDerived}.ShowSelectionControl" /> to false to use the trailing slot and show selection another way.
/// </para>
/// <para>Item height follows the line count: 56dp for one line, 72dp for two, and 88dp for three, where elements top-align.</para>
/// </remarks>
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.SsrCompatible,
    CompatibilitySummary = "Renders static list item slots.",
    CompatibilityDetails = "All slots render in static SSR; interactivity comes only from the content placed in them.")]
public partial class NTListItemContent {
    private const int _maxLines = 3;

    /// <summary>Gets or sets the label text. Material 3 requires label text on every item.</summary>
    [Parameter, EditorRequired]
    public string? Headline { get; set; }

    /// <summary>Gets or sets extra content rendered after <see cref="Headline" /> in the label line.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Gets or sets the overline above the label.</summary>
    [Parameter]
    public string? Overline { get; set; }

    /// <summary>Gets or sets the supporting text below the label.</summary>
    [Parameter]
    public string? SupportingText { get; set; }

    /// <summary>Gets or sets how many lines of supporting text show before it is truncated, from 1 to 3.</summary>
    [Parameter]
    public int SupportingTextMaxLines { get; set; } = 1;

    /// <summary>Gets or sets the leading icon, a visual cue related to the label.</summary>
    [Parameter]
    public NTIcon? LeadingIcon { get; set; }

    /// <summary>Gets or sets one or two characters shown in a 40dp circular leading avatar.</summary>
    [Parameter]
    public string? LeadingAvatar { get; set; }

    /// <summary>Gets or sets the source of a 56dp leading image. The image is decorative; the label names the item.</summary>
    [Parameter]
    public string? LeadingImage { get; set; }

    /// <summary>Gets or sets other leading content, such as a video thumbnail or a custom avatar.</summary>
    [Parameter]
    public RenderFragment? Leading { get; set; }

    /// <summary>Gets or sets trailing meta text, such as a price, count, or date.</summary>
    [Parameter]
    public string? TrailingText { get; set; }

    /// <summary>Gets or sets a trailing status icon, such as locked or pinned. It is not interactive.</summary>
    [Parameter]
    public NTIcon? TrailingIcon { get; set; }

    /// <summary>Gets or sets trailing content, such as up to three icon buttons or a switch.</summary>
    [Parameter]
    public RenderFragment? Trailing { get; set; }

    [CascadingParameter]
    private NTViewItemSelection? Selection { get; set; }

    private bool HasLeading => LeadingIcon is not null || !string.IsNullOrWhiteSpace(LeadingAvatar) || !string.IsNullOrWhiteSpace(LeadingImage) || Leading is not null;

    private bool HasTrailing => Selection is not null || !string.IsNullOrWhiteSpace(TrailingText) || TrailingIcon is not null || Trailing is not null;

    private string? SelectionIcon => Selection switch {
        null => null,
        { Multiple: true } => Selection.Selected ? "check_box" : "check_box_outline_blank",
        _ => Selection.Selected ? "radio_button_checked" : "radio_button_unchecked"
    };

    private int SupportingLines => string.IsNullOrWhiteSpace(SupportingText) ? 0 : Math.Clamp(SupportingTextMaxLines, 1, _maxLines);

    private int LineCount => Math.Min(_maxLines, 1 + (string.IsNullOrWhiteSpace(Overline) ? 0 : 1) + SupportingLines);

    private string SupportingClass => SupportingLines > 1 ? $"nt-list-item-supporting nt-list-item-supporting-lines-{SupportingLines}" : "nt-list-item-supporting";

    /// <inheritdoc />
    public override string? ElementClass => CssClassBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .AddClass("nt-list-item-content")
        .AddClass("nt-list-item-content-two-line", LineCount == 2)
        .AddClass("nt-list-item-content-three-line", LineCount == 3)
        .Build();

    /// <inheritdoc />
    public override string? ElementStyle => CssStyleBuilder.Create()
        .AddFromAdditionalAttributes(AdditionalAttributes)
        .Build();

    /// <inheritdoc />
    protected override void OnParametersSet() {
        base.OnParametersSet();
        if (CountSet(LeadingIcon is not null, !string.IsNullOrWhiteSpace(LeadingAvatar), !string.IsNullOrWhiteSpace(LeadingImage), Leading is not null) > 1) {
            throw new InvalidOperationException($"{nameof(NTListItemContent)} shows one leading element. Set only one of {nameof(LeadingIcon)}, {nameof(LeadingAvatar)}, {nameof(LeadingImage)}, or {nameof(Leading)}.");
        }

        var trailingCount = CountSet(!string.IsNullOrWhiteSpace(TrailingText), TrailingIcon is not null, Trailing is not null);
        if (trailingCount > 1) {
            throw new InvalidOperationException($"{nameof(NTListItemContent)} shows one trailing element. Set only one of {nameof(TrailingText)}, {nameof(TrailingIcon)}, or {nameof(Trailing)}.");
        }
        if (trailingCount > 0 && Selection is not null) {
            throw new InvalidOperationException($"In a selectable list the trailing slot holds the selection control. Remove {nameof(TrailingText)}, {nameof(TrailingIcon)}, and {nameof(Trailing)}, or set the list's ShowSelectionControl to false.");
        }
    }

    private static int CountSet(params ReadOnlySpan<bool> slots) {
        var count = 0;
        foreach (var set in slots) {
            count += set ? 1 : 0;
        }
        return count;
    }
}
