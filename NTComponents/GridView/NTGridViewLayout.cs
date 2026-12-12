namespace NTComponents;

/// <summary>
///     How <see cref="NTGridView{TItem}" /> arranges its cards.
/// </summary>
/// <remarks>
///     <para>Both layouts measure how many columns fit from <see cref="NTGridView{TItem}.MinItemWidth" /> and keep the cards in reading order.</para>
/// </remarks>
public enum NTGridViewLayout {

    /// <summary>
    ///     Cards line up in rows, and every card in a row is as tall as the tallest one.
    /// </summary>
    /// <remarks>
    ///     <para>Use this when cards share one shape, such as a photo, title, and short text, so the grid reads as an even set of rows.</para>
    /// </remarks>
    Standard,

    /// <summary>
    ///     Each card keeps its own height and goes into the shortest column, so columns fill without gaps. Material 3 calls this a
    ///     staggered grid.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Use this when card heights differ, such as photos with different aspect ratios or notes of different lengths. Images in <see cref="NTGridItemContent" /> keep their own aspect ratio
    ///         instead of the 16:9 crop. The page script places the cards; until it runs, cards keep their own heights in rows.
    ///     </para>
    ///     <para>
    ///         Up and Down move focus to the card above or below in the same column. Alt with Up or Down moves a card one row's worth of positions in the reading order.
    ///     </para>
    /// </remarks>
    Masonry
}
