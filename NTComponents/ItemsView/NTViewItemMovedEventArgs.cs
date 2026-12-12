namespace NTComponents;

/// <summary>Describes an item the user moved by dragging or with the keyboard in an <see cref="NTListView{TItem}" />.</summary>
/// <param name="Item">The moved item.</param>
/// <param name="OldIndex">The zero-based position the item had in the whole list.</param>
/// <param name="NewIndex">The zero-based position the item should have in the whole list.</param>
public sealed record NTViewItemMovedEventArgs<TItem>(TItem Item, int OldIndex, int NewIndex) {
    /// <summary>Applies the move to a list that holds every item in display order.</summary>
    /// <param name="items">The items, in the order the list shows them.</param>
    public void ApplyTo(IList<TItem> items) {
        ArgumentNullException.ThrowIfNull(items);
        if (OldIndex == NewIndex || OldIndex < 0 || OldIndex >= items.Count || NewIndex < 0 || NewIndex >= items.Count) {
            return;
        }

        var item = items[OldIndex];
        items.RemoveAt(OldIndex);
        items.Insert(NewIndex, item);
    }
}
