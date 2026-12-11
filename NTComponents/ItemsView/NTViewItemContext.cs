namespace NTComponents;

/// <summary>Describes the item an <see cref="NTListView{TItem}" /> is rendering, passed to its <c>ChildContent</c>.</summary>
/// <param name="Item">The item to render.</param>
/// <param name="Index">The zero-based position of the item in the whole list, including earlier pages, or -1 when unknown.</param>
/// <param name="Selected">Whether the item is selected.</param>
/// <param name="Disabled">Whether the item is disabled.</param>
public readonly record struct NTViewItemContext<TItem>(TItem Item, int Index, bool Selected, bool Disabled);
