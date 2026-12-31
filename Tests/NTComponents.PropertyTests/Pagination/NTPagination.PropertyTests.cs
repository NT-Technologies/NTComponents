using Microsoft.AspNetCore.Components;
using System.Globalization;

namespace NTComponents.PropertyTests.Pagination;

public class NTPagination_PropertyTests {
    [Fact]
    public void AnyPageOfItems_LinksARunOfRealPagesAroundIt() {
        Gen.Select(Gen.OneOf(Gen.Int[1, 100], Gen.Int[1, int.MaxValue]), Gen.Int[-1, 30], Gen.Int[-1, 40]).Sample((totalItemCount, pageSize, pageIndex) => {
            // Arrange
            using var context = new BunitContext();
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            context.SetRendererInfo(new RendererInfo("Server", true));
            var size = Math.Max(1, pageSize);
            var pageCount = Math.Max(1, (int)((totalItemCount + (long)size - 1) / size));

            // Act
            var cut = context.Render<NTPagination>(parameters => parameters
                .Add(pagination => pagination.TotalItemCount, totalItemCount)
                .Add(pagination => pagination.PageSize, pageSize)
                .Add(pagination => pagination.PageIndex, pageIndex)
                .Add(pagination => pagination.PageHrefTemplate, $"/items?page={NTPagination.PagePlaceholder}"));
            var pages = cut.FindAll("a[aria-label^='Page ']").Select(link => int.Parse(link.TextContent, CultureInfo.InvariantCulture)).ToArray();

            // Assert
            pages.Should().Equal(Enumerable.Range(pages[0], pages.Length)).And.OnlyContain(page => page >= 1 && page <= pageCount);
            if (pageIndex < pageCount) {
                pages.Should().Contain(Math.Max(0, pageIndex) + 1);
            }
        });
    }
}
