using NTComponents.CodeDocumentation;

namespace NTComponents;

/// <summary>
///     Renders one file row inside <see cref="NTFileUpload" />.
/// </summary>
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.SsrCompatible,
    CompatibilitySummary = "Renders one file row with status and progress markup.",
    CompatibilityDetails = "The item renders its name, status, percent, and progress bar purely from its parameters, so it needs no script or interactivity. NTFileUpload only produces items in an interactive render mode.")]
public partial class NTFileUploadItem;
