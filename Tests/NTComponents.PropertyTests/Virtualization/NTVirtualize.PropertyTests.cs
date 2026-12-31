using Microsoft.AspNetCore.Components;
using NTComponents.Virtualization;

namespace NTComponents.PropertyTests.Virtualization;

public class NTVirtualize_PropertyTests {
    [Fact]
    public void AnyScrolling_ShowsTheRowsOfTheWindowInOrder() {
        Gen.Select(Gen.Int[0, 60], Gen.Int[1, 12], Gen.Select(Gen.Int[-5, 80], Gen.Int[1, 15]).Array[1, 8]).Sample((itemCount, maxCachedItemCount, windows) => {
            // Arrange
            using var context = new BunitContext();
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            context.SetRendererInfo(new RendererInfo("Server", true));
            var items = Enumerable.Range(0, itemCount).Select(index => $"Row {index}").ToArray();
            var cut = context.Render<NTVirtualize<string>>(parameters => parameters
                .Add(virtualize => virtualize.ItemsProvider, request => ValueTask.FromResult(new NTVirtualizeItemsProviderResult<string>([.. items.Skip(request.StartIndex).Take(request.Count ?? itemCount)], itemCount)))
                .Add(virtualize => virtualize.ItemTemplate, item => builder => builder.AddMarkupContent(0, $"<p>{item}</p>"))
                .Add(virtualize => virtualize.MaxCachedItemCount, maxCachedItemCount)
                .Add(virtualize => virtualize.ScrollDebounceMilliseconds, 0));

            // The first load tells the virtualizer how many rows there are
            cut.InvokeAsync(() => cut.Instance.LoadItems(0, 0, 0, 1)).GetAwaiter().GetResult();

            foreach (var (start, count) in windows) {
                // Act
                cut.InvokeAsync(() => cut.Instance.LoadItems(0, 0, start, count)).GetAwaiter().GetResult();

                // Assert: a window past the end moves back to the last rows, and cached rows after the window may follow it
                var first = Math.Min(Math.Max(0, start), Math.Max(0, itemCount - count));
                var shown = cut.FindAll("p").Select(row => row.TextContent).ToArray();
                shown.Take(count).Should().Equal(items.Skip(first).Take(count));
                shown.Should().Equal(items.Skip(first).Where(shown.Contains));
            }
        });
    }
}
