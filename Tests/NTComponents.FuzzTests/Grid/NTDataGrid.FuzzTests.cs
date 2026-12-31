using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using NTComponents.FuzzTests.Support;
using System.Text;

namespace NTComponents.FuzzTests.Grid;

/// <summary>A page's query string holds its grid's page, page size and sorts, and anyone can write it: the grid shows a page that exists. Any exception is a finding.</summary>
internal static class NTDataGrid_FuzzTests {
    private const int RowCount = 3;

    public static void RenderAtUrl(ReadOnlySpan<byte> data) {
        // A host only ever passes on an escaped URL.
        if (!Uri.TryCreate("https://example.test/orders?" + Encoding.UTF8.GetString(data), UriKind.Absolute, out var uri)) {
            return;
        }

        var startIndex = -1;
        var services = new ServiceCollection().AddSingleton<IJSRuntime, NoJSRuntime>().AddSingleton<NavigationManager>(new PageNavigation(uri.AbsoluteUri)).BuildServiceProvider();
        using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        renderer.Dispatcher.InvokeAsync(() => renderer.RenderComponentAsync<NTDataGrid<string>>(ParameterView.FromDictionary(new Dictionary<string, object?> {
            [nameof(NTDataGrid<string>.ShowPagination)] = true,
            [nameof(NTDataGrid<string>.PersistPageSizeInQuery)] = true,
            [nameof(NTDataGrid<string>.PageSizeOptions)] = (int[])[1, 2],
            [nameof(NTDataGrid<string>.ItemsProvider)] = (NTDataGridItemsProvider<string>)(request => {
                startIndex = request.StartIndex;
                return ValueTask.FromResult(new NTItemsProviderResult<string>([.. Enumerable.Range(0, RowCount).Select(index => $"Row {index}").Skip(request.StartIndex).Take(request.Count ?? RowCount)], RowCount));
            }),
            [nameof(NTDataGrid<string>.ChildContent)] = (RenderFragment)(builder => {
                builder.OpenComponent<NTPropertyColumn<string, int>>(0);
                builder.AddAttribute(1, nameof(NTPropertyColumn<string, int>.Property), (System.Linq.Expressions.Expression<Func<string, int>>)(row => row.Length));
                builder.CloseComponent();
            })
        }))).GetAwaiter().GetResult();

        if (startIndex is < 0 or >= RowCount) {
            throw new InvalidOperationException($"{uri.Query} shows rows from {startIndex}, but there are only {RowCount}.");
        }
    }

    private sealed class PageNavigation : NavigationManager {
        public PageNavigation(string uri) => Initialize("https://example.test/", uri);
    }
}
