using NTComponents.FuzzTests.Form;
using NTComponents.FuzzTests.Grid;
using NTComponents.FuzzTests.MCP;
using NTComponents.FuzzTests.Site;
using NTComponents.FuzzTests.Virtualization;
using SharpFuzz;

var targets = new Dictionary<string, ReadOnlySpanAction> {
    ["catalog_search"] = NTComponentsCatalog_FuzzTests.Search,
    ["currency_input"] = NTInputCurrency_FuzzTests.Parse,
    ["grid_url"] = NTDataGrid_FuzzTests.RenderAtUrl,
    ["items_provider_request"] = NTItemsProviderRequest_FuzzTests.Bind,
    ["phone_input"] = NTInputText_FuzzTests.ParsePhone,
    ["theme_files"] = MaterialThemeCssConverter_FuzzTests.Convert
};

if (args is not [var name] || !targets.TryGetValue(name, out var target)) {
    Console.WriteLine(string.Join(Environment.NewLine, targets.Keys));
    return args is ["--list"] ? 0 : 2;
}

// Tests/fuzz.cs sets FUZZ_PROGRESS to show progress: report the inputs run so far on stderr, four times a second.
long runs = 0;
using var progress = Environment.GetEnvironmentVariable("FUZZ_PROGRESS") is null ? null : new Timer(_ => Console.Error.WriteLine($"fuzz-progress {Interlocked.Read(ref runs)}"), null, 0, 250);

Fuzzer.LibFuzzer.Run(data => {
    Interlocked.Increment(ref runs);
    target(data);
});
return 0;
