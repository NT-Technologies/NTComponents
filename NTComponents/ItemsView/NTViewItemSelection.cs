namespace NTComponents;

/// <summary>The selection state NTListView cascades to each item's <see cref="NTListItemContent" />, which draws the selection control from it.</summary>
internal sealed record NTViewItemSelection(bool Multiple, bool Selected);
