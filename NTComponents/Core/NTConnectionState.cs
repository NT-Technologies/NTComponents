namespace NTComponents.Core;

/// <summary>
///     Whether Blazor can handle a component's events.
/// </summary>
internal enum NTConnectionState {

    /// <summary>
    ///     Blazor handles events.
    /// </summary>
    Connected,

    /// <summary>
    ///     The component is prerendered, and Blazor has not connected yet.
    /// </summary>
    Connecting,

    /// <summary>
    ///     The component is on a page without a render mode, so Blazor never connects.
    /// </summary>
    Static
}
