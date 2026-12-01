using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using NTComponents.CodeDocumentation;

namespace NTComponents;

/// <summary>
///     A Blazor component that renders a custom script element with a specified source.
/// </summary>
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.SsrCompatible,
    CompatibilitySummary = "Renders a page-script marker that the browser-side loader runs.",
    CompatibilityDetails = "Static SSR emits the custom nt-page-script element with the requested source, and the shipped loader script loads it in the browser without an interactive render mode.")]
public class NTPageScript : ComponentBase {

    /// <summary>
    ///     Gets or sets the source URL of the script.
    /// </summary>
    [Parameter, EditorRequired]
    public string Src { get; set; } = default!;

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder) {
        builder.OpenElement(0, "nt-page-script");
        builder.AddAttribute(1, "src", Src);
        builder.CloseElement();
    }
}
