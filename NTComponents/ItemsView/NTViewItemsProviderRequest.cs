namespace NTComponents;

/// <summary>Represents a data request issued by <see cref="NTListView{TItem}" />.</summary>
public readonly struct NTViewItemsProviderRequest {
    /// <summary>Gets the zero-based index of the first requested item.</summary>
    public int StartIndex { get; init; }

    /// <summary>Gets the maximum number of requested items, or <see langword="null" /> when the provider may return all items.</summary>
    public int? Count { get; init; }

    /// <summary>Gets the cancellation token for the request.</summary>
    public CancellationToken CancellationToken { get; init; }
}
