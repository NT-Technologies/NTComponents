namespace NTComponents.CodeDocumentation;

/// <summary>
///     Describes generated documentation metadata that cannot be inferred from XML comments alone.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum, AllowMultiple = false, Inherited = false)]
public sealed class NTDocumentationAttribute : Attribute {

    /// <summary>
    ///     Gets or sets the component render compatibility classification.
    /// </summary>
    public NTComponentRenderCompatibility RenderCompatibility { get; init; } = NTComponentRenderCompatibility.Unknown;

    /// <summary>
    ///     Gets or sets short compatibility text for badges and summaries.
    /// </summary>
    public string? CompatibilitySummary { get; init; }

    /// <summary>
    ///     Gets or sets detailed render compatibility guidance.
    /// </summary>
    public string? CompatibilityDetails { get; init; }
}

/// <summary>
///     Describes how a component behaves when rendered without an interactive Blazor circuit or WebAssembly runtime.
/// </summary>
/// <remarks>
///     Classify by the component's own behavior: its markup plus the script or JavaScript module it ships. Ignore callbacks that only notify
///     the consumer, such as <c>OnClickCallback</c> or <c>BindAfter</c>, because static SSR consumers can wire their own script instead. Count
///     behavior the component itself implements through Blazor events or .NET callbacks. For form inputs, working includes posting the value
///     with the form.
/// </remarks>
public enum NTComponentRenderCompatibility {

    /// <summary>
    ///     Compatibility has not been reviewed yet.
    /// </summary>
    Unknown,

    /// <summary>
    ///     The component's primary behavior works only in an interactive render mode.
    /// </summary>
    InteractiveRequired,

    /// <summary>
    ///     The component works fully in static SSR using only its markup and its own script or JavaScript module.
    /// </summary>
    SsrCompatible,

    /// <summary>
    ///     The component works in static SSR, but some of its own features or elements work only in an interactive render mode.
    /// </summary>
    ProgressivelyEnhanced
}
