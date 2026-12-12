namespace NTComponents;

/// <summary>Selection modes for <see cref="NTListView{TItem}" />. A list has exactly one selection mode at a time.</summary>
public enum NTViewSelectionMode {
    /// <summary>Items are not selectable. The list is a single-action, multi-action, or non-interactive list.</summary>
    None,

    /// <summary>One item can be selected, like a radio group.</summary>
    Single,

    /// <summary>Any number of items can be selected, like a checkbox group.</summary>
    Multiple
}
