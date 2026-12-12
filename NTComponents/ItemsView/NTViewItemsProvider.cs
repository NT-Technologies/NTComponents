namespace NTComponents;

/// <summary>Provides items to an <see cref="NTListView{TItem}" />.</summary>
public delegate ValueTask<NTItemsProviderResult<TItem>> NTViewItemsProvider<TItem>(NTViewItemsProviderRequest request) where TItem : class;
