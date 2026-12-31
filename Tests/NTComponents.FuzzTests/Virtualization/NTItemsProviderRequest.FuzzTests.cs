using Microsoft.AspNetCore.Http;
using NTComponents.Virtualization;
using System.Text;

namespace NTComponents.FuzzTests.Virtualization;

/// <summary>A request's query string comes from the network: it binds, or returns null for a bad request. Any exception is a finding.</summary>
internal static class NTItemsProviderRequest_FuzzTests {
    public static void Bind(ReadOnlySpan<byte> data) {
        var context = new DefaultHttpContext { Request = { QueryString = new QueryString("?" + Encoding.UTF8.GetString(data)) } };

        // The sorts are parsed only when they are read.
        _ = NTItemsProviderRequest.BindAsync(context).Result?.SortOnProperties;
    }
}
