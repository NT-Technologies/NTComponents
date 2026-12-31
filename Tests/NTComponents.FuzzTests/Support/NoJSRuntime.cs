using Microsoft.JSInterop;

namespace NTComponents.FuzzTests.Support;

/// <summary>The JavaScript runtime of a static page, which has none.</summary>
internal sealed class NoJSRuntime : IJSRuntime {
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new InvalidOperationException("Static rendering calls no JavaScript.");

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => throw new InvalidOperationException("Static rendering calls no JavaScript.");
}
