using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace NTComponents.PropertyTests.Grid;

public class NTDataGrid_PropertyTests {
    private const string Host = "https://example.test/orders";

    // Few distinct values, so sorts tie and a second sort matters.
    private static readonly Gen<Row[]> _rows = Gen.Select(Gen.OneOf("a", "b", "B", "é"), Gen.Int[0, 2]).Array[0, 12].Select(values => values.Select((value, index) => new Row(value.Item1, value.Item2, index)).ToArray());

    // Query parts of the host page, written in ways the grid must not rewrite: repeated keys, no value, and both encodings of a space.
    private static readonly Gen<string[]> _hostParts = Gen.OneOf("tag=x", "tag=y", "q=a+b%26c", "q=a%20b", "flag", "empty=", "page=9").Array[0, 4];

    [Fact]
    public void AnySortsAndPages_ShowTheSameRowsAsLinq() {
        Gen.Select(_rows, Gen.Int[1, 5], Gen.Bool, Gen.OneOf("Name", "Size", "next", "previous", "last").Array[0, 8]).Sample((rows, pageSize, allowMultiSort, clicks) => {
            // Arrange
            using var context = CreateContext();
            var cut = RenderGrid(context, rows, pageSize, allowMultiSort);
            var sorts = new List<(string Column, bool Descending)>();
            var page = 0;
            var lastPage = Math.Max(0, (rows.Length - 1) / pageSize);

            foreach (var click in clicks) {
                // Act
                if (click is "Name" or "Size") {
                    cut.FindAll(".nt-data-grid-sort-link").Single(button => button.TextContent.Contains(click)).Click();
                }
                else {
                    cut.Find($".pagination-{click}-page").Click();
                }

                // The model: a header goes ascending, descending, off, and returns to the first page
                if (click is "Name" or "Size") {
                    var index = sorts.FindIndex(sort => sort.Column == click);
                    var wasDescending = index >= 0 && sorts[index].Descending;
                    if (!allowMultiSort) {
                        sorts.RemoveAll(sort => sort.Column != click);
                        index = Math.Min(index, 0);
                    }

                    if (index < 0) {
                        sorts.Add((click, false));
                    }
                    else if (wasDescending) {
                        sorts.RemoveAt(index);
                    }
                    else {
                        sorts[index] = (click, true);
                    }

                    page = 0;
                }
                else {
                    page = click == "last" ? lastPage : Math.Clamp(page + (click == "next" ? 1 : -1), 0, lastPage);
                }

                // Assert
                ShownIds(cut).Should().Equal(Sort(rows, sorts).Skip(page * pageSize).Take(pageSize).Select(row => row.Id));
            }
        });
    }

    [Fact]
    public void AnyShownView_IsTheSameForAGridOpenedAtItsUrl() {
        Gen.Select(_rows, Gen.Int[1, 5], _hostParts, Gen.OneOf("Name", "Size", "next", "last").Array[0, 6]).Sample((rows, pageSize, hostParts, clicks) => {
            // Arrange
            using var context = CreateContext();
            var cut = RenderGrid(context, rows, pageSize);
            foreach (var click in clicks) {
                if (click is "Name" or "Size") {
                    cut.FindAll(".nt-data-grid-sort-link").Single(button => button.TextContent.Contains(click)).Click();
                }
                else {
                    cut.Find($".pagination-{click}-page").Click();
                }
            }

            // Act
            using var reopened = CreateContext(hostParts.Length == 0 ? Host : $"{Host}?{string.Join('&', hostParts)}");
            var navigation = reopened.Services.GetRequiredService<NavigationManager>();
            navigation.NavigateTo(navigation.GetUriWithQueryParameters(cut.Instance.QueryParameters));
            var second = RenderGrid(reopened, rows, pageSize);

            // Assert
            ShownIds(second).Should().Equal(ShownIds(cut));
        });
    }

    [Fact]
    public void AnyPageInTheUrl_ShowsThatPageOrTheLastOne() {
        Gen.Select(_rows, Gen.Int[1, 5], Gen.OneOf(Gen.Int[-1, 14], Gen.Int[int.MaxValue / 5, int.MaxValue])).Sample((rows, pageSize, page) => {
            // Arrange
            using var context = CreateContext($"{Host}?ntdg-page={page}");

            // Act
            var cut = RenderGrid(context, rows, pageSize);

            // Assert
            var lastPage = Math.Max(1, (rows.Length + pageSize - 1) / pageSize);
            ShownIds(cut).Should().Equal(rows.Skip((Math.Clamp(page, 1, lastPage) - 1) * pageSize).Take(pageSize).Select(row => row.Id));
        });
    }

    [Fact]
    public void AnyHostQuery_IsKeptAsWrittenByEveryLink() {
        Gen.Select(_hostParts, _hostParts, Gen.Bool, Gen.OneOf("", "#details")).Sample((before, after, hasGridPart, fragment) => {
            // Arrange
            string[] gridPart = hasGridPart ? ["ntdg-page=2"] : [];
            using var context = CreateContext($"{Host}?{string.Join('&', [.. before, .. gridPart, .. after])}{fragment}", interactive: false);

            // Act
            var cut = RenderGrid(context, [new("a", 1, 0), new("b", 1, 1), new("c", 1, 2)], pageSize: 1);
            var hrefs = cut.FindAll("a[href]").Select(link => link.GetAttribute("href")!).ToArray();

            // Assert
            hrefs.Should().NotBeEmpty();
            foreach (var href in hrefs) {
                var uri = new Uri(href);
                uri.Query.TrimStart('?').Split('&').Where(part => !part.StartsWith("ntdg-")).Should().Equal([.. before, .. after]);
                uri.Fragment.Should().Be(fragment);
            }
        });
    }

    private static BunitContext CreateContext(string uri = Host, bool interactive = true) {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.SetRendererInfo(new RendererInfo(interactive ? "Server" : "Static", interactive));
        context.Services.GetRequiredService<NavigationManager>().NavigateTo(uri);
        return context;
    }

    private static IRenderedComponent<NTDataGrid<Row>> RenderGrid(BunitContext context, Row[] rows, int pageSize, bool allowMultiSort = true) => context.Render<NTDataGrid<Row>>(parameters => parameters
        .Add(grid => grid.Items, rows.AsQueryable())
        .Add(grid => grid.RowKey, row => row.Id)
        .Add(grid => grid.ShowPagination, true)
        .Add(grid => grid.PageSize, pageSize)
        .Add(grid => grid.AllowMultiSort, allowMultiSort)
        .AddChildContent<NTPropertyColumn<Row, string>>(column => column.Add(c => c.Property, row => row.Name))
        .AddChildContent<NTPropertyColumn<Row, int>>(column => column.Add(c => c.Property, row => row.Size))
        .AddChildContent<NTPropertyColumn<Row, int>>(column => column.Add(c => c.Property, row => row.Id)));

    private static IEnumerable<int> ShownIds(IRenderedComponent<NTDataGrid<Row>> cut) => cut.FindAll("tbody tr").Where(row => row.Children.Length == 3).Select(row => int.Parse(row.Children[2].TextContent.Trim()));

    private static IEnumerable<Row> Sort(IEnumerable<Row> rows, List<(string Column, bool Descending)> sorts) {
        // Stable sorts applied from the last to the first give the first the highest priority.
        foreach (var (column, descending) in Enumerable.Reverse(sorts)) {
            rows = column == "Name"
                ? descending ? rows.OrderByDescending(row => row.Name) : rows.OrderBy(row => row.Name)
                : descending ? rows.OrderByDescending(row => row.Size) : rows.OrderBy(row => row.Size);
        }

        return rows;
    }

    private sealed record Row(string Name, int Size, int Id);
}
